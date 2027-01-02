using System.Net;
using System.Text;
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
using Badger.Host.Mcp;
namespace Badger.Tests.Features.AccessControl.Tests;

[Trait("Category", "WebIntegration")]
public sealed class TeamRoleTransportTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldPreserveLaterAuthorityAndLogicalIdentityGivenHttpOrMcpRetries(bool mcp)
    {
        // Arrange
        await using var api = mcp ? null : Factory();
        await using var tools = mcp ? McpFactory() : null;
        var services = api?.Services ?? tools!.Services;
        using var client = api?.CreateClient() ?? tools!.CreateClient();
        if (mcp)
            await McpHostSession.SignInAsync(client, services, "team-role-transport");
        else
            await LoginAsync(client);
        await using var scenario = mcp ? await McpScenario.ConnectAsync(client, new Uri(client.BaseAddress!, "/mcp"), TestContext.Current.CancellationToken) : null;
        var tenant = Uuid.CreateVersion4();
        var team = Uuid.CreateVersion4();
        var role = BuiltInRbac.ComplianceManagementRoleId(tenant);
        var first = new AssignTeamRole(tenant, team, role, 0).OperationId;
        var removal = new RemoveTeamRole(tenant, team, role, 1).OperationId;
        var next = new AssignTeamRole(tenant, team, role, 2).OperationId;
        await SendAsync(remove: false, 0);
        await SendAsync(remove: true, 1);

        // Act
        await SendAsync(remove: false, 0);
        await SendAsync(remove: false, 2);
        await SendAsync(remove: true, 1);
        await using var scope = services.CreateAsyncScope();
        var owner = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new TeamRole(tenant, team, role), TestContext.Current.CancellationToken);
        var facts = new List<DomainEvent>();
        await foreach (var record in services.GetRequiredService<IEventStore>().ReadAsync(owner.Stream, 0))
            facts.Add(record.Event);

        // Assert
        Assert.Equal(next, owner.AssignmentId);
        Assert.Equal(3UL, owner.Version);
        Assert.Equal(3, facts.Count);
        Assert.Collection(facts,
            fact => AssertAccepted(first, Assert.IsType<TeamRoleAssigned>(fact).CommandId, fact),
            fact => AssertAccepted(removal, Assert.IsType<TeamRoleRemoved>(fact).CommandId, fact),
            fact => AssertAccepted(next, Assert.IsType<TeamRoleAssigned>(fact).CommandId, fact));

        async Task SendAsync(bool remove, ulong revision)
        {
            if (scenario is not null)
            {
                var arguments = new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenant.ToString(),
                    ["team_id"] = team.ToString(),
                    ["role_id"] = role.ToString(),
                    ["expected_revision"] = revision,
                };
                await scenario.When(remove ? "bdgrz.rbac.team-role.remove" : "bdgrz.rbac.team-role.assign", arguments)
                    .ExpectSuccess();
                return;
            }
            var path = $"/v1/teams/{team}/role-assignments/{role}";
            using var body = new StringContent($"{{\"expected_revision\":{revision}}}", Encoding.UTF8, "application/json");
            using var response = remove
                ? await client.ForTenant(tenant).DeleteAsync($"{path}?expected_revision={revision}")
                : await client.ForTenant(tenant).PutAsync(path, body);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Theory]
    [InlineData("", "", HttpStatusCode.NotFound)]
    [InlineData("malformed", "", HttpStatusCode.BadRequest)]
    [InlineData("00000000-0000-0000-0000-000000000000", "", HttpStatusCode.BadRequest)]
    [InlineData("{role}", "", HttpStatusCode.OK)]
    [InlineData("{role}", ",\"role_id\":\"{role}\"", HttpStatusCode.OK)]
    [InlineData("{role}", ",\"role_id\":\"dc97120d-631c-4aa7-ae05-ecf9e5d18791\"", HttpStatusCode.BadRequest)]
    [InlineData("{role}", ",\"role_id\":null", HttpStatusCode.BadRequest)]
    [InlineData("{role}", ",\"role_id\":\"malformed\"", HttpStatusCode.BadRequest)]
    public async Task ShouldValidateRequiredRouteIdentityGivenAnAuthorizedHttpCommand(
        string identity, string duplicate, HttpStatusCode expected)
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        await LoginAsync(client);
        var tenant = Uuid.CreateVersion4();
        var team = Uuid.CreateVersion4();
        var role = BuiltInRbac.ComplianceManagementRoleId(tenant);
        var routed = identity.Replace("{role}", role.ToString(), StringComparison.Ordinal);
        using var body = new StringContent("{\"expected_revision\":0" +
            duplicate.Replace("{role}", role.ToString(), StringComparison.Ordinal) + "}", Encoding.UTF8, "application/json");

        // Act
        using var response = await client.ForTenant(tenant).PutAsync(
            $"/v1/teams/{team}/role-assignments/{routed}", body, cancellationToken: TestContext.Current.CancellationToken);
        await using var scope = factory.Services.CreateAsyncScope();
        var owner = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new TeamRole(tenant, team, role), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(expected == HttpStatusCode.OK ? 1UL : 0UL, owner.Version);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("malformed")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task ShouldRejectMissingOrInvalidTypedIdentityGivenMcpInput(string? roleId)
    {
        // Arrange
        await using var factory = McpFactory();
        using var client = factory.CreateClient();
        await McpHostSession.SignInAsync(client, factory.Services, "team-role-transport");
        await using var scenario = await McpScenario.ConnectAsync(client, new Uri(client.BaseAddress!, "/mcp"), TestContext.Current.CancellationToken);
        var tenant = Uuid.CreateVersion4();
        var arguments = new Dictionary<string, object?>
        {
            ["tenant_id"] = tenant.ToString(),
            ["team_id"] = Uuid.CreateVersion4().ToString(),
            ["expected_revision"] = 0,
        };
        if (roleId is not null)
            arguments["role_id"] = roleId;

        // Act
        var tools = await scenario.ListTools(TestContext.Current.CancellationToken);
        var result = await scenario.When("bdgrz.rbac.team-role.assign", arguments, TestContext.Current.CancellationToken);

        // Assert
        var tool = Assert.Single(tools, item => item.Name == "bdgrz.rbac.team-role.assign");
        var required = tool.InputSchema.GetProperty("required").EnumerateArray().Select(item => item.GetString()).ToArray();
        Assert.Contains("team_id", required);
        Assert.Contains("role_id", required);
        var properties = tool.InputSchema.GetProperty("properties").EnumerateObject().Select(item => item.Name).ToArray();
        Assert.DoesNotContain("command_id", properties);
        Assert.DoesNotContain("assignment_id", properties);
        Assert.True(result.IsError);
    }

    static void AssertAccepted(Uuid expected, Uuid accepted, DomainEvent fact)
    {
        Assert.Equal(expected, accepted);
        Assert.Equal(expected, fact.Metadata.CausationId);
        var actor = fact is TeamRoleAssigned assigned ? assigned.Actor : ((TeamRoleRemoved)fact).Actor;
        Assert.Equal(actor, fact.Metadata.Actor);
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
        using var body = new StringContent("{\"email_address\":\"team-role-transport@example.com\"}", Encoding.UTF8, "application/json");
        using var response = await client.PostAsync("/v1/developer-user-sessions", body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
