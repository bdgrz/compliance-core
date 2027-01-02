using System.Globalization;
using System.Net;
using System.Text.Json;
using Badger.Features.AccessControl.Services;

namespace Badger.Tests.E2E;

/// <summary>Waits for the authority that tenant bootstrap gives through the built-in teams.</summary>
static class TeamAuthorityE2ESupport
{
    // After a broker restore, split-host workers replay every per-tenant projector before the directories
    // catch up, so allow well beyond ordinary lag.
    static readonly TimeSpan Limit = TimeSpan.FromSeconds(120);

    public static Task WaitForFounderAdministrationAsync(HttpClient founder, Guid tenantId) =>
        WaitForFounderAdministrationAsync(founder, tenantId.ToString());

    public static Task WaitForFounderAdministrationAsync(HttpClient founder, string tenantId) =>
        WaitForFounderAdministrationAsync(founder, Uuid.Parse(tenantId, CultureInfo.InvariantCulture));

    /// <summary>Waits until the founder administers the tenant as a member of the Administrators team.</summary>
    public static async Task WaitForFounderAdministrationAsync(HttpClient founder, Uuid tenantId)
    {
        using var session = await founder.GetAsync("/auth/session");
        Assert.Equal(HttpStatusCode.OK, session.StatusCode);
        using var document = JsonDocument.Parse(await session.Content.ReadAsStringAsync());
        var userId = document.RootElement.GetProperty("id").GetString();
        var teamId = BuiltInRbac.AdministratorsTeamId(tenantId).ToString();
        var roleId = BuiltInRbac.TenantAdministrationRoleId(tenantId).ToString();
        await WaitAsync(founder, tenantId, $"/v1/members/{userId}/access", access =>
            access.GetProperty("paths").EnumerateArray().Any(path =>
                path.GetProperty("team_id").GetString() == teamId &&
                path.GetProperty("role_id").GetString() == roleId &&
                Permits(path.GetProperty("permissions"))) &&
            Permits(access.GetProperty("effective_permissions")));
    }

    /// <summary>Waits until the Power Users team holds the Compliance Lead role for the whole organization.</summary>
    public static async Task WaitForPowerUsersTeamRoleAsync(HttpClient administrator, Uuid tenantId)
    {
        var roleId = BuiltInRbac.ComplianceManagementRoleId(tenantId).ToString();
        await WaitAsync(administrator, tenantId, $"/v1/teams/{BuiltInRbac.PowerUsersTeamId(tenantId)}/roles", page =>
            page.GetProperty("items").EnumerateArray().Any(item =>
                item.GetProperty("role_id").GetString() == roleId && IsOrganizationWide(item)));
    }

    static bool Permits(JsonElement permissions)
    {
        var names = permissions.EnumerateArray().Select(permission => permission.GetString()).ToHashSet();
        return names.Contains(RbacPermissions.TenantRbacManage) && names.Contains(RbacPermissions.ProgramManage);
    }

    static bool IsOrganizationWide(JsonElement item) =>
        !item.TryGetProperty("scope", out var scope) || scope.ValueKind == JsonValueKind.Null ||
        scope.GetProperty("kind").GetString() == "organization";

    static async Task WaitAsync(HttpClient client, Uuid tenantId, string path, Func<JsonElement, bool> ready)
    {
        var deadline = DateTimeOffset.UtcNow.Add(Limit);
        string? lastObservation = null;
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.ForTenant(tenantId).GetAsync(path);
            var body = await response.Content.ReadAsStringAsync();
            lastObservation = $"{(int)response.StatusCode} {body}";
            if (response.StatusCode == HttpStatusCode.OK)
            {
                using var document = JsonDocument.Parse(body);
                if (ready(document.RootElement))
                    return;
            }
            else
                Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden or
                    HttpStatusCode.Conflict, lastObservation);
            await Task.Delay(250);
        }
        Assert.Fail($"{path} in tenant {tenantId} did not show the expected team authority; last GET: {lastObservation}");
    }
}
