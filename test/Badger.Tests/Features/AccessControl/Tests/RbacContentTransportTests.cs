using System.Net;
using System.Net.Http.Json;
using System.Text;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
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
using Badger.Features.NamedRecords.Processes;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Tests;
using Badger.Host.Mcp;
namespace Badger.Tests.Features.AccessControl.Tests;

[Trait("Category", "WebIntegration")]
public sealed class RbacContentTransportTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldReplayRetriesAndConflictOnChangedContentGivenHttpOrMcpTeamOperations(bool mcp)
    {
        // Arrange
        await using var api = mcp ? null : Factory();
        await using var tools = mcp ? McpFactory() : null;
        var services = api?.Services ?? tools!.Services;
        using var client = api?.CreateClient() ?? tools!.CreateClient();
        if (mcp)
            await McpHostSession.SignInAsync(client, services, "rbac-content-transport");
        else
            await LoginAsync(client);
        await using var scenario = mcp ? await McpScenario.ConnectAsync(client, new Uri(client.BaseAddress!, "/mcp"), TestContext.Current.CancellationToken) : null;
        var tenant = Uuid.CreateVersion4();
        var team = Uuid.CreateVersion4();
        var deletion = new DeleteTeam(tenant, team).OperationId;

        // Act
        await DefineAsync("Reviewers", succeeds: true);
        await DefineAsync("Reviewers", succeeds: true);
        await DefineAsync("Auditors", succeeds: false);
        await DeleteAsync();
        await DeleteAsync();
        await DefineAsync("Reviewers", succeeds: true);
        var facts = await FactsAsync(services, new Team(tenant, team).Stream);

        // Assert
        var defined = Assert.Single(facts.OfType<TeamDefined>());
        Assert.Equal("Reviewers", defined.Name);
        Assert.Equal(team, defined.CommandId);
        var deleted = Assert.Single(facts.OfType<TeamDeleted>());
        Assert.Equal(deletion, deleted.CommandId);

        async Task DefineAsync(string name, bool succeeds)
        {
            if (scenario is not null)
            {
                var call = scenario.When("bdgrz.rbac.team.define", new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenant.ToString(),
                    ["team_id"] = team.ToString(),
                    ["name"] = name,
                });
                if (succeeds)
                    await call.ExpectSuccess();
                else
                    await call.ExpectFailure();
                return;
            }
            using var response = await client.ForTenant(tenant).PutAsJsonAsync($"/v1/teams/{team}", new { name });
            Assert.Equal(succeeds ? HttpStatusCode.OK : HttpStatusCode.Conflict, response.StatusCode);
        }

        async Task DeleteAsync()
        {
            if (scenario is not null)
            {
                await scenario.When("bdgrz.rbac.team.delete", new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenant.ToString(),
                    ["team_id"] = team.ToString(),
                }).ExpectSuccess();
                return;
            }
            using var response = await client.ForTenant(tenant).DeleteAsync($"/v1/teams/{team}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Theory]
    [InlineData("", HttpStatusCode.NotFound)]
    [InlineData("malformed", HttpStatusCode.BadRequest)]
    [InlineData("00000000-0000-0000-0000-000000000000", HttpStatusCode.BadRequest)]
    [InlineData("{role}", HttpStatusCode.OK)]
    public async Task ShouldValidateRequiredRouteIdentityGivenAnAuthorizedRoleDeletion(
        string identity, HttpStatusCode expected)
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        await LoginAsync(client);
        var tenant = Uuid.CreateVersion4();
        var role = Uuid.CreateVersion4();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var seeded = await scope.ServiceProvider.GetRequiredService<IAggregateExecutor>().ExecuteAsync(
                new Role(tenant, role), item => AggregateOutcome.CommitOnSuccess(item.Define("Reviewer")),
                new RequestDispatchContext(RequestActor.System), CancellationToken.None);
            Assert.True(seeded.IsSuccess);
        }

        // Act
        using var response = await client.ForTenant(tenant).DeleteAsync(
            $"/v1/roles/{identity.Replace("{role}", role.ToString(), StringComparison.Ordinal)}", cancellationToken: TestContext.Current.CancellationToken);
        var facts = await FactsAsync(factory.Services, new Role(tenant, role).Stream);

        // Assert
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(expected == HttpStatusCode.OK ? 1 : 0, facts.OfType<RoleDeleted>().Count());
    }

    [Fact]
    public async Task ShouldRetireTheOldMethodsGivenIdentifiedTeamRoleAndSlugOperations()
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        await LoginAsync(client);
        var tenant = Uuid.CreateVersion4();
        var team = $"/v1/teams/{Uuid.CreateVersion4()}";
        var role = $"/v1/roles/{Uuid.CreateVersion4()}";

        // Act
        using var postTeam = await client.ForTenant(tenant).PostAsJsonAsync(team, new { name = "Reviewers" }, cancellationToken: TestContext.Current.CancellationToken);
        using var deleteTeam = await client.ForTenant(tenant).PutAsJsonAsync($"{team}/deletions/{Uuid.CreateVersion4()}", new { }, cancellationToken: TestContext.Current.CancellationToken);
        using var postRole = await client.ForTenant(tenant).PostAsJsonAsync(role, new { name = "Reviewer" }, cancellationToken: TestContext.Current.CancellationToken);
        using var deleteRole = await client.ForTenant(tenant).PutAsJsonAsync($"{role}/deletions/{Uuid.CreateVersion4()}", new { }, cancellationToken: TestContext.Current.CancellationToken);
        using var postSlug = await client.ForTenant(tenant).PostAsJsonAsync("/v1/slug-changes", new { slug = "acme-next" }, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, postTeam.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deleteTeam.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, postRole.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deleteRole.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, postSlug.StatusCode);
    }

    [Theory]
    [InlineData("malformed", HttpStatusCode.BadRequest)]
    [InlineData("00000000-0000-0000-0000-000000000000", HttpStatusCode.BadRequest)]
    public async Task ShouldValidateTheSlugChangeIdentityGivenAMalformedRoute(string commandId, HttpStatusCode expected)
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        await LoginAsync(client);
        using var body = new StringContent("{\"slug\":\"acme-next\",\"expected_revision\":0}", Encoding.UTF8,
            "application/json");

        // Act
        using var response = await client.ForTenant(Uuid.CreateVersion4()).PutAsync($"/v1/slug-changes/{commandId}", body, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData("bdgrz.rbac.team.delete", null)]
    [InlineData("bdgrz.rbac.team.delete", "malformed")]
    [InlineData("bdgrz.rbac.role.delete", null)]
    [InlineData("bdgrz.rbac.role.delete", "00000000-0000-0000-0000-000000000000")]
    [InlineData("bdgrz.tenant.change-slug", null)]
    public async Task ShouldRejectMissingOrInvalidTypedIdentityGivenMcpInput(string tool, string? value)
    {
        // Arrange
        await using var factory = McpFactory();
        using var client = factory.CreateClient();
        await McpHostSession.SignInAsync(client, factory.Services, "rbac-content-transport");
        await using var scenario = await McpScenario.ConnectAsync(client, new Uri(client.BaseAddress!, "/mcp"), TestContext.Current.CancellationToken);
        var arguments = new Dictionary<string, object?>
        {
            ["tenant_id"] = Uuid.CreateVersion4().ToString(),
        };
        var identity = tool switch
        {
            "bdgrz.rbac.team.delete" => "team_id",
            "bdgrz.rbac.role.delete" => "role_id",
            _ => "command_id",
        };
        if (identity == "command_id")
        {
            arguments["slug"] = "acme-next";
            arguments["expected_revision"] = 0;
        }
        if (value is not null)
            arguments[identity] = value;

        // Act
        var tools = await scenario.ListTools(TestContext.Current.CancellationToken);
        var result = await scenario.When(tool, arguments, TestContext.Current.CancellationToken);

        // Assert
        var listed = Assert.Single(tools, item => item.Name == tool);
        Assert.Contains(identity, listed.InputSchema.GetProperty("required").EnumerateArray().Select(item => item.GetString()));
        Assert.Equal(identity == "command_id", listed.InputSchema.GetProperty("properties").TryGetProperty("command_id", out _));
        Assert.True(result.IsError);
    }

    static async Task<List<DomainEvent>> FactsAsync(IServiceProvider services, EventStreamAddress stream)
    {
        var facts = new List<DomainEvent>();
        await foreach (var record in services.GetRequiredService<IEventStore>().ReadAsync(stream, 0))
            facts.Add(record.Event);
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
        using var body = new StringContent("{\"email_address\":\"rbac-content-transport@example.com\"}", Encoding.UTF8, "application/json");
        using var response = await client.PostAsync("/v1/developer-user-sessions", body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
