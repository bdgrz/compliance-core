using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Events;
using Badger.Features.Exports.Commands;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Workforce.Models;
using Badger.Tests;
using Badger.Host.Mcp;
namespace Badger.Tests.Features.AccessControl.Tests;

[Trait("Category", "WebIntegration")]
public sealed class MemberTransitionTransportTests
{
    const string OperationId = "0a5b3f0b-6d8e-4d6b-a0c7-7a7bdbf20001";

    [Theory]
    [InlineData("suspend")]
    [InlineData("deprovision")]
    [InlineData("reinstate")]
    public async Task ShouldAcceptWithFrozenResponseAndAdmitOnceGivenExactHttpRetries(string route)
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        await LoginAsync(client);
        var tenant = Uuid.CreateVersion4();
        var user = Uuid.CreateVersion4();
        var episode = await RegisterAsync(factory, tenant, user, suspended: route == "reinstate");
        var path = route switch
        {
            "suspend" => $"/v1/members/{user}/suspensions/{OperationId}",
            "deprovision" => $"/v1/members/{user}/deprovisioning/{OperationId}",
            _ => $"/v1/members/by-user/{user}/reinstatements/{OperationId}",
        };
        var revision = route == "reinstate" ? 2 : 1;
        object body = route == "reinstate"
            ? new { member_episode_id = episode, expected_member_revision = revision }
            : new { reason = "Access is no longer required.", member_episode_id = episode, expected_member_revision = revision };

        // Act
        using var first = await client.ForTenant(tenant).PutAsJsonAsync(path, body, cancellationToken: TestContext.Current.CancellationToken);
        var firstBody = await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var retry = await client.ForTenant(tenant).PutAsJsonAsync(path, body, cancellationToken: TestContext.Current.CancellationToken);
        var retryBody = await retry.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var facts = await GuardFactsAsync(factory, tenant);

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, retry.StatusCode);
        Assert.Equal(firstBody, retryBody);
        using var document = JsonDocument.Parse(firstBody);
        Assert.Equal(OperationId, document.RootElement.GetProperty("operation_id").GetString());
        Assert.Equal("accepted", document.RootElement.GetProperty("state").GetString());
        Assert.Single(facts.OfType<TenantManagerSourceMutationAdmitted>());
    }

    [Theory]
    [InlineData("malformed", HttpStatusCode.BadRequest)]
    [InlineData("00000000-0000-0000-0000-000000000000", HttpStatusCode.BadRequest)]
    public async Task ShouldRejectInvalidCommandIdentityGivenAnAuthorizedSuspension(string commandId,
        HttpStatusCode expected)
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        await LoginAsync(client);
        var tenant = Uuid.CreateVersion4();
        var user = Uuid.CreateVersion4();
        var episode = await RegisterAsync(factory, tenant, user, suspended: false);

        // Act
        using var response = await client.ForTenant(tenant).PutAsJsonAsync($"/v1/members/{user}/suspensions/{commandId}",
            new { reason = "Access is no longer required.", member_episode_id = episode, expected_member_revision = 1 }, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expected, response.StatusCode);
        Assert.Empty(await GuardFactsAsync(factory, tenant));
    }

    [Fact]
    public async Task ShouldRetireTheOldMemberRoutesGivenIdentifiedMemberTransitions()
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        await LoginAsync(client);
        var tenant = Uuid.CreateVersion4();
        var user = Uuid.CreateVersion4();

        // Act
        using var suspend = await client.ForTenant(tenant).PostAsJsonAsync($"/v1/members/{user}/suspensions", new { }, cancellationToken: TestContext.Current.CancellationToken);
        using var reinstate = await client.ForTenant(tenant).DeleteAsync($"/v1/members/{user}/suspensions", cancellationToken: TestContext.Current.CancellationToken);
        using var deprovision = await client.ForTenant(tenant).PostAsJsonAsync($"/v1/members/{user}/deprovisioning", new { }, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, suspend.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, reinstate.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deprovision.StatusCode);
    }

    [Theory]
    [InlineData("bdgrz.tenant.member.suspend")]
    [InlineData("bdgrz.tenant.member.reinstate")]
    public async Task ShouldRequireTypedIdentityGivenMcpMemberTransitionTool(string tool)
    {
        // Arrange
        await using var factory = McpFactory();
        using var client = factory.CreateClient();
        await McpHostSession.SignInAsync(client, factory.Services, "member-transition-transport");
        await using var scenario = await McpScenario.ConnectAsync(client, new Uri(client.BaseAddress!, "/mcp"), TestContext.Current.CancellationToken);

        // Act
        var tools = await scenario.ListTools(TestContext.Current.CancellationToken);

        // Assert
        var listed = Assert.Single(tools, item => item.Name == tool);
        var required = listed.InputSchema.GetProperty("required").EnumerateArray().Select(item => item.GetString()).ToArray();
        Assert.Contains("command_id", required);
        Assert.Contains("member_episode_id", required);
        Assert.Contains("expected_member_revision", required);
    }

    static async Task<Uuid> RegisterAsync(WebApplicationFactory<Program> factory, Uuid tenant, Uuid user, bool suspended)
    {
        var episode = Uuid.CreateVersion4();
        await using var scope = factory.Services.CreateAsyncScope();
        var executor = scope.ServiceProvider.GetRequiredService<IAggregateExecutor>();
        var system = new RequestDispatchContext(RequestActor.System);
        Assert.True((await executor.ExecuteAsync(new Member(tenant, user), member =>
            AggregateOutcome.CommitOnSuccess(member.Register(commandId: episode)), system, CancellationToken.None)).IsSuccess);
        if (suspended)
            Assert.True((await executor.ExecuteAsync(new Member(tenant, user), member =>
                AggregateOutcome.CommitOnSuccess(member.Suspend(Uuid.CreateVersion4(), "Alex Admin",
                    DateTimeOffset.UtcNow, "Employment ended.")), system, CancellationToken.None)).IsSuccess);
        return episode;
    }

    static async Task<List<DomainEvent>> GuardFactsAsync(WebApplicationFactory<Program> factory, Uuid tenant)
    {
        var facts = new List<DomainEvent>();
        try
        {
            await foreach (var record in factory.Services.GetRequiredService<IEventStore>()
                               .ReadAsync(new TenantManagerGuard(tenant).Stream, 0))
                facts.Add(record.Event);
        }
        catch (InvalidOperationException)
        {
            // An unknown stream reads as empty.
        }

        return facts;
    }

    static WebApplicationFactory<Program> Factory() => ProviderHttpMcpTests.CreateFactory()
        .WithWebHostBuilder(builder => builder.ConfigureServices(AllowEveryPermission));

    static WebApplicationFactory<McpProgram> McpFactory() => ProviderHttpMcpTests.CreateMcpFactory()
        .WithWebHostBuilder(builder => builder.ConfigureServices(AllowEveryPermission));

    static void AllowEveryPermission(IServiceCollection services)
    {
        services.RemoveAll<IPermissionAuthorizer>();
        services.AddSingleton<IPermissionAuthorizer>(new RecordingPermissionAuthorizer(true));
    }

    static async Task LoginAsync(HttpClient client)
    {
        using var body = new StringContent("{\"email_address\":\"member-transition-transport@example.com\"}", Encoding.UTF8, "application/json");
        using var response = await client.PostAsync("/v1/developer-user-sessions", body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
