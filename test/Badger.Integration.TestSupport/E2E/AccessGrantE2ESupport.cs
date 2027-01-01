using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.E2E;

static class AccessGrantE2ESupport
{
    public static Task<Uuid> IssueFounderOrganizationGrantAsync(HttpClient client, Guid tenantId) =>
        IssueFounderOrganizationGrantAsync(client, tenantId.ToString());

    public static Task<Uuid> IssueFounderOrganizationGrantAsync(HttpClient client, string tenantId) =>
        IssueFounderOrganizationGrantAsync(client, Uuid.Parse(tenantId, CultureInfo.InvariantCulture));

    public static Task<Uuid> IssueFounderOrganizationGrantForProgramPathAsync(HttpClient client,
        string path)
    {
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var tenantIndex = Array.IndexOf(segments, "tenants");
        Assert.True(tenantIndex >= 0 && tenantIndex + 2 < segments.Length &&
            segments[tenantIndex + 2] == "programs", "The path must identify a tenant's programs.");
        return IssueFounderOrganizationGrantAsync(client, segments[tenantIndex + 1]);
    }

    public static async Task<Uuid> IssueFounderOrganizationGrantAsync(HttpClient client, Uuid tenantId)
    {
        using var session = await client.GetAsync("/auth/session");
        Assert.Equal(HttpStatusCode.OK, session.StatusCode);
        using var document = JsonDocument.Parse(await session.Content.ReadAsStringAsync());
        var userId = Uuid.Parse(document.RootElement.GetProperty("id").GetString()!,
            CultureInfo.InvariantCulture);
        return await IssueOrganizationGrantAsync(client, tenantId, "member",
            RbacIds.Member(tenantId, userId), BuiltInRbac.TenantAdministrationRoleId(tenantId),
            "founder-setup");
    }

    public static Task<Uuid> IssuePowerUserTeamOrganizationGrantAsync(HttpClient client,
        Uuid tenantId) => IssueOrganizationGrantAsync(client, tenantId, "team",
        BuiltInRbac.PowerUsersTeamId(tenantId), BuiltInRbac.ComplianceManagementRoleId(tenantId),
        "power-user-team-setup");

    static async Task<Uuid> IssueOrganizationGrantAsync(HttpClient client, Uuid tenantId,
        string principalKind, Uuid principalId, Uuid roleId, string sourceId)
    {
        var grantId = Uuid.CreateVersion4();
        var path = $"/api/v1/tenants/{tenantId}/access-grants/{grantId}";
        var listPath = $"/api/v1/tenants/{tenantId}/access-grants";
        using (var existing = await client.GetAsync(listPath))
        {
            if (existing.StatusCode == HttpStatusCode.OK)
            {
                using var grants = JsonDocument.Parse(await existing.Content.ReadAsStringAsync());
                foreach (var grant in grants.RootElement.GetProperty("grants").EnumerateArray())
                {
                    var terms = grant.GetProperty("terms");
                    if (terms.GetProperty("source").GetProperty("id").GetString() == sourceId &&
                        terms.GetProperty("role_id").GetString() == roleId.ToString() &&
                        terms.GetProperty("principal").GetProperty("kind").GetString() ==
                        principalKind &&
                        terms.GetProperty("principal").GetProperty("id").GetString() ==
                        principalId.ToString() &&
                        (!grant.TryGetProperty("revoked_at", out var revoked) ||
                         revoked.ValueKind == JsonValueKind.Null))
                        return Uuid.Parse(grant.GetProperty("grant_id").GetString()!,
                            CultureInfo.InvariantCulture);
                }
            }
        }
        var proposal = new
        {
            principal = new { kind = principalKind, id = principalId.ToString() },
            role_id = roleId.ToString(),
            scope = new { kind = "organization", id = tenantId.ToString() },
            source = new { kind = "manual", id = sourceId },
            effective_from = DateTimeOffset.UtcNow.AddMinutes(-1),
            effective_until = (DateTimeOffset?)null,
        };

        // After a broker restore, split-host workers replay every per-tenant projector before permissions
        // catch up, so allow well beyond ordinary lag.
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        string? lastResponse = null;
        var succeeded = false;
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var issued = await client.PostAsJsonAsync(path, new { proposal });
            if (issued.IsSuccessStatusCode)
            {
                succeeded = true;
                break;
            }
            lastResponse = $"{(int)issued.StatusCode} {await issued.Content.ReadAsStringAsync()}";
            Assert.True(issued.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                lastResponse);
            await Task.Delay(250);
        }

        Assert.True(succeeded,
            $"The {principalKind} could not receive organization grant {grantId} in tenant {tenantId}: " +
            lastResponse);

        var projectionDeadline = DateTimeOffset.UtcNow.AddSeconds(120);
        string? lastProjection = null;
        while (DateTimeOffset.UtcNow < projectionDeadline)
        {
            using var listed = await client.GetAsync(listPath);
            if (listed.StatusCode == HttpStatusCode.OK)
            {
                using var grants = JsonDocument.Parse(await listed.Content.ReadAsStringAsync());
                var items = grants.RootElement.GetProperty("grants").EnumerateArray();
                if (items.Any(grant =>
                        grant.GetProperty("grant_id").GetString() == grantId.ToString()))
                    return grantId;
                lastProjection = $"200 OK; {items.Count()} grant(s) projected";
            }
            else
                lastProjection = $"{(int)listed.StatusCode} {await listed.Content.ReadAsStringAsync()}";
            await Task.Delay(250);
        }

        throw new TimeoutException($"{principalKind} organization grant {grantId} in tenant {tenantId} " +
            $"did not reach the projection; last GET: {lastProjection}");
    }
}
