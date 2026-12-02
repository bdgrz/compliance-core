using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.AccessControl.Processes;
using Bdgrz.Compliance.Features.AccessControl.Projections;
using Bdgrz.Compliance.Features.AccessControl.Rules;
using Bdgrz.Compliance.Features.AccessControl.Services;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.AuditPackages.Rules;
using Bdgrz.Compliance.Features.AuditPopulations.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Processes;
using Bdgrz.Compliance.Features.Boundaries.Rules;
using Bdgrz.Compliance.Features.Commitments.Rules;
using Bdgrz.Compliance.Features.ControlMappings.History;
using Bdgrz.Compliance.Features.Controls.Contracts;
using Bdgrz.Compliance.Features.Controls.Rules;
using Bdgrz.Compliance.Features.Evaluations.Rules;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.Incidents.Rules;
using Bdgrz.Compliance.Features.NamedRecords.Contracts;
using Bdgrz.Compliance.Features.NamedRecords.Models;
using Bdgrz.Compliance.Features.NamedRecords.Processes;
using Bdgrz.Compliance.Features.NativeOperations.History;
using Bdgrz.Compliance.Features.Operations.History;
using Bdgrz.Compliance.Features.Operations.Models;
using Bdgrz.Compliance.Features.PolicyDistribution.Processes;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Programs.Readers;
using Bdgrz.Compliance.Features.Providers.History;
using Bdgrz.Compliance.Features.Providers.Rules;
using Bdgrz.Compliance.Features.Readiness.Rules;
using Bdgrz.Compliance.Features.Remediation.Processes;
using Bdgrz.Compliance.Features.Remediation.Rules;
using Bdgrz.Compliance.Features.Retention.Models;
using Bdgrz.Compliance.Features.Risks.Models;
using Bdgrz.Compliance.Features.SourceFacts.Models;
using Bdgrz.Compliance.Features.SourceFacts.Rules;
using Bdgrz.Compliance.Features.SystemDescription.Projections;
using Bdgrz.Compliance.Features.Tenants.Models;
using Bdgrz.Compliance.Features.Tenants.Processes;
using Bdgrz.Compliance.Features.UserIdentities.Models;
using Bdgrz.Compliance.Features.UserIdentities.Processes;
using Bdgrz.Compliance.Features.Work.Models;
using Bdgrz.Compliance.Tests.Features.AccessControl.Tests;
using Bdgrz.Compliance.Features.Exports.Commands;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
using Bdgrz.Compliance.Features.Tenants.Commands;
using Bdgrz.Compliance.Features.UserIdentities.Aggregates;
namespace Bdgrz.Compliance.Tests.E2E;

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

        using var registerResponse = await client.PostAsJsonAsync(
            "/api/v1/tenants",
            new { name = "E2E Permission Grant", slug = $"e2e-permission-{Guid.NewGuid():N}"[..24] });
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
