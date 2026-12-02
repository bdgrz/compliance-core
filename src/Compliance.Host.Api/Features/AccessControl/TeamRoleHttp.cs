using System.Globalization;
using Cntryl.Portia;
using Bdgrz.Compliance.Features.AccessControl.Commands;
using Bdgrz.Compliance.Features.AccessControl.Models;

namespace Bdgrz.Compliance.Features.AccessControl;

/// <summary>Binds the identity and scoped assignment selected for team-role removal.</summary>
public static class TeamRoleHttp
{
    public static PortiaEndpointConfiguration<RemoveTeamRole> ConfigureRemove(
        PortiaEndpointConfiguration<RemoveTeamRole> configuration) => configuration
        .OnBind(BindRemove)
        .Parameter<Uuid>("Tenant-Id", PortiaHttpParameterLocation.Header)
        .Parameter<Uuid>("team_id", PortiaHttpParameterLocation.Route)
        .Parameter<Uuid>("role_id", PortiaHttpParameterLocation.Route)
        .Parameter<ulong>("expected_revision", PortiaHttpParameterLocation.Query)
        .Parameter<string>("scope_kind", PortiaHttpParameterLocation.Query, required: false,
            description: "Scope kind: organization, program, engagement, shared_resource, application or system_instance. Omit for organization scope.")
        .Parameter<Uuid>("scope_id", PortiaHttpParameterLocation.Query, required: false,
            description: "Required when scope_kind is supplied.")
        .Parameter<string>("scope_resource_type", PortiaHttpParameterLocation.Query, required: false,
            description: "Resource type for a shared_resource scope.");

    public static RemoveTeamRole BindRemove(HttpContext context)
    {
        var tenantId = ParseId(SingleHeader(context, "Tenant-Id"), "Tenant-Id");
        var teamId = ParseId(context.Request.RouteValues["team_id"]?.ToString(), "team_id");
        var roleId = ParseId(context.Request.RouteValues["role_id"]?.ToString(), "role_id");
        var revisionValue = SingleQuery(context, "expected_revision");
        if (!ulong.TryParse(revisionValue, NumberStyles.None, CultureInfo.InvariantCulture, out var revision))
            throw new BadHttpRequestException("Invalid expected_revision.");

        var kindValue = SingleQuery(context, "scope_kind");
        var idValue = SingleQuery(context, "scope_id");
        var resourceType = SingleQuery(context, "scope_resource_type");
        if (kindValue is null && idValue is null && resourceType is null)
            return new RemoveTeamRole(tenantId, teamId, roleId, revision);

        var kind = kindValue switch
        {
            "organization" => AccessGrantScopeKind.Organization,
            "program" => AccessGrantScopeKind.Program,
            "engagement" => AccessGrantScopeKind.Engagement,
            "shared_resource" => AccessGrantScopeKind.SharedResource,
            "application" => AccessGrantScopeKind.Application,
            "system_instance" => AccessGrantScopeKind.SystemInstance,
            _ => throw new BadHttpRequestException("Invalid scope_kind."),
        };
        var scopeId = ParseId(idValue, "scope_id");
        if (resourceType is not null && (resourceType.Length == 0 || kind != AccessGrantScopeKind.SharedResource))
            throw new BadHttpRequestException("Invalid scope_resource_type.");
        return new RemoveTeamRole(tenantId, teamId, roleId, revision, new AccessGrantScope(kind, scopeId, resourceType));
    }

    static string? SingleHeader(HttpContext context, string name)
    {
        var values = context.Request.Headers[name];
        return values.Count == 1 ? values[0] : throw new BadHttpRequestException($"Invalid {name}.");
    }

    static string? SingleQuery(HttpContext context, string name)
    {
        if (!context.Request.Query.TryGetValue(name, out var values))
            return null;
        return values.Count == 1 ? values[0] : throw new BadHttpRequestException($"Invalid {name}.");
    }

    static Uuid ParseId(string? value, string name) =>
        Uuid.TryParse(value, CultureInfo.InvariantCulture, out var id) && id != Uuid.Empty
            ? id : throw new BadHttpRequestException($"Invalid {name}.");
}
