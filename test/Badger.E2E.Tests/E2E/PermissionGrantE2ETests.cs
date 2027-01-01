using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Projections;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Exports.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Commands;
using Badger.Features.UserIdentities.Aggregates;
namespace Badger.Tests.E2E;

/// <summary>
///     Exercises the real permission-grant round trip against a live Fitz broker: register a
///     tenant (which provisions built-in teams, the role catalog, and permissions through real
///     <see cref="FitzPermissionProjection" /> writes), then confirm the creator can actually read
///     a permission-gated resource. This is precisely the path that silently never worked when
///     <c>PermissionProjectionState.RolePermissions</c> was a <c>Dictionary&lt;Uuid, ...&gt;</c> --
///     every real write threw mid-transaction, so no permission was ever durably granted, and
///     every tenant-scoped request was forbidden forever. See <see cref="PermissionProjectionState" />
///     for that history; this test is what should have caught it before a human had to.
/// </summary>
[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class PermissionGrantE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    [Fact]
    public async Task ShouldGrantCreatorTenantAccessGivenMaterializedRolePermission()
    {
        // Arrange
        await using var factory = E2EAppFactory.Create(broker);
        using var client = factory.CreateClient();
        await LogInAsDeveloperAsync(client);

        using var registerResponse = await client.PostAsJsonAsync("/api/v1/tenants", new { name = "E2E Permission Grant", slug = $"e2e-permission-{Guid.NewGuid():N}"[..24] }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, registerResponse.StatusCode);
        var tenant = await registerResponse.Content.ReadFromJsonAsync<TenantRegistrationDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.NotNull(tenant);
        var tenantId = Uuid.Parse(tenant.TenantId, CultureInfo.InvariantCulture);
        var administratorsTeamId = BuiltInRbac.AdministratorsTeamId(tenantId);

        // Act: tenant bootstrap grants the creator TenantAccess asynchronously, through
        // a real write -> real materialize -> real read cycle, so poll rather than assume it has
        // landed by the time RegisterTenant returns.
        HttpResponseMessage? getTeamResponse = null;
        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (DateTimeOffset.UtcNow < deadline)
        {
            getTeamResponse?.Dispose();
            getTeamResponse = await client.GetAsync(
                $"/api/v1/tenants/{tenantId}/teams/{administratorsTeamId}", CancellationToken.None);
            if (getTeamResponse.StatusCode == HttpStatusCode.OK)
                break;

            await Task.Delay(TimeSpan.FromMilliseconds(250), Xunit.TestContext.Current.CancellationToken);
        }

        // Assert
        Assert.NotNull(getTeamResponse);
        Assert.Equal(HttpStatusCode.OK, getTeamResponse.StatusCode);
        var team = await getTeamResponse.Content.ReadFromJsonAsync<TeamDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.NotNull(team);
        Assert.Equal(BuiltInRbac.AdministratorsTeamName, team.Name);

        var teamsPath = $"/api/v1/tenants/{tenantId}/teams";
        using (var zeroLimit = await client.GetAsync($"{teamsPath}?limit=0", Xunit.TestContext.Current.CancellationToken))
        using (var oversizedLimit = await client.GetAsync($"{teamsPath}?limit=201", Xunit.TestContext.Current.CancellationToken))
        using (var malformedCursor = await client.GetAsync(
                   $"{teamsPath}?cursor=not-a-cursor", Xunit.TestContext.Current.CancellationToken))
        {
            Assert.Equal(HttpStatusCode.BadRequest, zeroLimit.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, oversizedLimit.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, malformedCursor.StatusCode);
        }
        await using (var mcp = await McpScenario.ConnectAsync(client,
                         new Uri(client.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
        {
            _ = await mcp.When("bdgrz.rbac.team.list", new Dictionary<string, object?>
            {
                ["tenant_id"] = tenant.TenantId,
            }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            _ = await mcp.When("bdgrz.rbac.team.list", new Dictionary<string, object?>
            {
                ["tenant_id"] = tenant.TenantId,
                ["cursor"] = "not-a-cursor",
            }, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
        }

        using var suspend = await client.PostAsync($"/api/v1/tenants/{tenantId}/suspensions", null, Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, suspend.StatusCode);
        using var blocked = await client.GetAsync($"/api/v1/tenants/{tenantId}/teams/{administratorsTeamId}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);

        using var reactivate = await client.DeleteAsync($"/api/v1/tenants/{tenantId}/suspensions", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, reactivate.StatusCode);
        using var restored = await client.GetAsync($"/api/v1/tenants/{tenantId}/teams/{administratorsTeamId}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
    }

    static async Task LogInAsDeveloperAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/v1/developer-user-sessions",
            new RegistrationDocument($"e2e-{Guid.NewGuid():N}@example.com"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    sealed record RegistrationDocument(
        [property: JsonPropertyName("email_address")] string EmailAddress);

    sealed record TenantRegistrationDocument(
        [property: JsonPropertyName("tenant_id")] string TenantId,
        string Slug);

    sealed record TeamDocument(
        [property: JsonPropertyName("team_id")] string TeamId,
        string Name);
}
