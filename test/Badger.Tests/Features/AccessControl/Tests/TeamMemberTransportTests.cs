using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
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
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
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
using Badger.Features.SystemDescription.Aggregates;
using Badger.Tests;
using Badger.Host.Mcp;
namespace Badger.Tests.Features.AccessControl.Tests;

[Trait("Category", "WebIntegration")]
public sealed class TeamMemberTransportTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldReplayCompletedResponseAndAppendOnceGivenHttpOrMcpRetries(bool mcp)
    {
        // Arrange
        await using var api = mcp ? null : Factory();
        await using var tools = mcp ? McpFactory() : null;
        var services = api?.Services ?? tools!.Services;
        using var client = api?.CreateClient() ?? tools!.CreateClient();
        if (mcp)
            await McpHostSession.SignInAsync(client, services, "team-member-transport");
        else
            await LoginAsync(client);
        await using var scenario = mcp ? await McpScenario.ConnectAsync(client, new Uri(client.BaseAddress!, "/mcp"), TestContext.Current.CancellationToken) : null;
        var tenant = Uuid.CreateVersion4();
        var team = Uuid.CreateVersion4();
        var member = RbacIds.Member(tenant, UserId);
        var episode = await RegisterAsync(services, tenant);
        await DefineTeamAsync(services, tenant, team);
        var assignment = new AssignTeamMember(tenant, team, member, episode, 0, 0).OperationId;
        var removal = new RemoveTeamMember(tenant, team, member, episode, 1, 1).OperationId;
        await SendAsync(assignment, false, 0, 0);
        await SendAsync(removal, true, 1, 1);

        // Act
        await SendAsync(assignment, false, 0, 0);
        await SendAsync(removal, true, 1, 1);
        await using var scope = services.CreateAsyncScope();
        var owner = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new TeamMember(tenant, team, member), TestContext.Current.CancellationToken);
        var facts = new List<DomainEvent>();
        await foreach (var record in services.GetRequiredService<IEventStore>().ReadAsync(owner.Stream, 0))
            facts.Add(record.Event);

        // Assert
        Assert.False(owner.IsAssigned);
        Assert.Equal(2UL, owner.Version);
        Assert.Collection(facts,
            fact => Assert.Equal(assignment, Assert.IsType<TeamMemberAssigned>(fact).CommandId),
            fact => Assert.Equal(removal, Assert.IsType<TeamMemberRemoved>(fact).CommandId));

        async Task SendAsync(Uuid operationId, bool remove, long revision, long generation)
        {
            if (scenario is not null)
            {
                var arguments = new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenant.ToString(),
                    ["team_id"] = team.ToString(),
                    ["member_id"] = member.ToString(),
                    ["member_episode_id"] = episode.ToString(),
                    ["expected_assignment_revision"] = revision,
                    ["expected_assignment_generation"] = generation,
                };
                await scenario.When(remove ? "bdgrz.rbac.team-member.remove" : "bdgrz.rbac.team-member.assign", arguments)
                    .ExpectSuccess();
                return;
            }
            var path = $"/v1/teams/{team}/members/{member}";
            using var response = remove
                ? await client.ForTenant(tenant).DeleteAsync($"{path}?member_episode_id={episode}" +
                    $"&expected_assignment_revision={revision}&expected_assignment_generation={generation}")
                : await client.ForTenant(tenant).PutAsJsonAsync(path, new
                {
                    member_episode_id = episode,
                    expected_assignment_revision = revision,
                    expected_assignment_generation = generation,
                });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal(operationId.ToString(), document.RootElement.GetProperty("operation_id").GetString());
            Assert.Equal("completed", document.RootElement.GetProperty("state").GetString());
        }
    }

    [Theory]
    [InlineData("", "", HttpStatusCode.NotFound)]
    [InlineData("malformed", "", HttpStatusCode.BadRequest)]
    [InlineData("00000000-0000-0000-0000-000000000000", "", HttpStatusCode.BadRequest)]
    [InlineData("{member}", "", HttpStatusCode.OK)]
    [InlineData("{member}", ",\"member_id\":\"{member}\"", HttpStatusCode.OK)]
    [InlineData("{member}", ",\"member_id\":\"dc97120d-631c-4aa7-ae05-ecf9e5d18791\"", HttpStatusCode.BadRequest)]
    [InlineData("{member}", ",\"member_id\":null", HttpStatusCode.BadRequest)]
    [InlineData("{member}", ",\"member_id\":\"malformed\"", HttpStatusCode.BadRequest)]
    public async Task ShouldValidateRequiredRouteIdentityGivenAnAuthorizedHttpAssignment(
        string identity, string duplicate, HttpStatusCode expected)
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        await LoginAsync(client);
        var tenant = Uuid.CreateVersion4();
        var team = Uuid.CreateVersion4();
        var member = RbacIds.Member(tenant, UserId);
        var episode = await RegisterAsync(factory.Services, tenant);
        await DefineTeamAsync(factory.Services, tenant, team);
        var routed = identity.Replace("{member}", member.ToString(), StringComparison.Ordinal);
        using var body = new StringContent("{\"member_episode_id\":\"" + episode +
            "\",\"expected_assignment_revision\":0,\"expected_assignment_generation\":0" +
            duplicate.Replace("{member}", member.ToString(), StringComparison.Ordinal) + "}",
            Encoding.UTF8, "application/json");

        // Act
        using var response = await client.ForTenant(tenant).PutAsync(
            $"/v1/teams/{team}/members/{routed}", body, cancellationToken: TestContext.Current.CancellationToken);
        await using var scope = factory.Services.CreateAsyncScope();
        var owner = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new TeamMember(tenant, team, member), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(expected == HttpStatusCode.OK ? 1UL : 0UL, owner.Version);
    }

    [Fact]
    public async Task ShouldRetireTheOldMemberRoutesGivenIdentifiedTeamMemberCommands()
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        await LoginAsync(client);
        var tenant = Uuid.CreateVersion4();
        var member = RbacIds.Member(tenant, UserId);
        var path = $"/v1/teams/{Uuid.CreateVersion4()}/members/{member}";

        // Act
        using var post = await client.ForTenant(tenant).PostAsJsonAsync(path, new { }, cancellationToken: TestContext.Current.CancellationToken);
        using var assign = await client.ForTenant(tenant).PutAsJsonAsync($"{path}/{Uuid.CreateVersion4()}", new { }, cancellationToken: TestContext.Current.CancellationToken);
        using var remove = await client.ForTenant(tenant).PutAsJsonAsync(
            $"/v1/members/{member}/team-removals/{Uuid.CreateVersion4()}", new { }, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, post.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, assign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, remove.StatusCode);
    }

    [Theory]
    [InlineData("bdgrz.rbac.team-member.assign", null)]
    [InlineData("bdgrz.rbac.team-member.assign", "malformed")]
    [InlineData("bdgrz.rbac.team-member.assign", "00000000-0000-0000-0000-000000000000")]
    [InlineData("bdgrz.rbac.team-member.remove", null)]
    [InlineData("bdgrz.rbac.team-member.remove", "malformed")]
    public async Task ShouldRejectMissingOrInvalidTypedIdentityGivenMcpInput(string tool, string? memberId)
    {
        // Arrange
        await using var factory = McpFactory();
        using var client = factory.CreateClient();
        await McpHostSession.SignInAsync(client, factory.Services, "team-member-transport");
        await using var scenario = await McpScenario.ConnectAsync(client, new Uri(client.BaseAddress!, "/mcp"), TestContext.Current.CancellationToken);
        var tenant = Uuid.CreateVersion4();
        var arguments = new Dictionary<string, object?>
        {
            ["tenant_id"] = tenant.ToString(),
            ["team_id"] = Uuid.CreateVersion4().ToString(),
            ["member_episode_id"] = Uuid.CreateVersion4().ToString(),
            ["expected_assignment_revision"] = 0,
            ["expected_assignment_generation"] = 0,
        };
        if (memberId is not null)
            arguments["member_id"] = memberId;

        // Act
        var tools = await scenario.ListTools(TestContext.Current.CancellationToken);
        var result = await scenario.When(tool, arguments, TestContext.Current.CancellationToken);

        // Assert
        var listed = Assert.Single(tools, item => item.Name == tool);
        var required = listed.InputSchema.GetProperty("required").EnumerateArray().Select(item => item.GetString()).ToArray();
        Assert.Contains("team_id", required);
        Assert.Contains("member_id", required);
        Assert.Contains("member_episode_id", required);
        Assert.DoesNotContain("command_id", listed.InputSchema.GetProperty("properties").EnumerateObject().Select(item => item.Name));
        Assert.True(result.IsError);
    }

    static readonly Uuid UserId = Uuid.Parse("a1f455d2-fb10-4f28-a157-23e18e706e71", System.Globalization.CultureInfo.InvariantCulture);

    static async Task<Uuid> RegisterAsync(IServiceProvider services, Uuid tenant)
    {
        var episode = Uuid.CreateVersion4();
        await using var scope = services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<IAggregateExecutor>().ExecuteAsync(
            new Member(tenant, UserId), member => AggregateOutcome.CommitOnSuccess(member.Register(commandId: episode)),
            new RequestDispatchContext(RequestActor.System), CancellationToken.None);
        Assert.True(result.IsSuccess);
        return episode;
    }

    static async Task DefineTeamAsync(IServiceProvider services, Uuid tenant, Uuid team)
    {
        await using var scope = services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<IAggregateExecutor>().ExecuteAsync(
            new Team(tenant, team), item => AggregateOutcome.CommitOnSuccess(item.Define("Reviewers")),
            new RequestDispatchContext(RequestActor.System), CancellationToken.None);
        Assert.True(result.IsSuccess);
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
        using var body = new StringContent("{\"email_address\":\"team-member-transport@example.com\"}", Encoding.UTF8, "application/json");
        using var response = await client.PostAsync("/v1/developer-user-sessions", body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
