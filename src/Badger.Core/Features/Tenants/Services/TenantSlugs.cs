using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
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
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Models;
using Cntryl.Portia;
namespace Badger.Features.Tenants.Services;

/// <summary>
///     Normalizes and validates tenant slugs against the rule the backlog defines for R1-15: 4-63
///     characters, starts with a letter, ends with a letter or digit, no consecutive hyphens, not a
///     reserved top-level route, and not shaped like a <see cref="Uuid" /> (so a slug can never
///     collide with the <c>tenant_id</c> identifier format).
/// </summary>
public static class TenantSlugs
{
    // Every top-level server or client route segment. Adding a new top-level route requires adding
    // it here first, per the backlog's registry-ownership rule.
    static readonly HashSet<string> ReservedRoutes =
    [
        with(StringComparer.Ordinal),
        "api", "auth", "health", "healthz", "openapi", "login", "logout", "signup", "callback",
        "select", "tenants", "organizations", "new", "create", "account", "settings", "admin",
        "portfolio", "work", "my-work", "invitations", "invite", "help", "support", "docs",
        "status", "static", "assets", "www", "app",
        "mcp", "developer-login", "teams", "roles", "v1",
    ];

    internal static IEnumerable<string> ReservedRouteSegments => ReservedRoutes;

    public static bool IsReservedRoute(string segment) => ReservedRoutes.Contains(segment);

    public static bool TryNormalize(string? value, out string normalized) =>
        TryNormalize(value, out normalized, out _);

    public static bool TryNormalize(string? value, out string normalized, out string reason) =>
        TryNormalizeCore(value, out normalized, out reason, rejectReserved: true);

    internal static bool TryNormalizeForLookup(string? value, out string normalized) =>
        TryNormalizeCore(value, out normalized, out _, rejectReserved: false);

    static bool TryNormalizeCore(string? value, out string normalized, out string reason, bool rejectReserved)
    {
        normalized = value?.Trim().ToLowerInvariant() ?? string.Empty;
        reason = string.Empty;
        if (normalized.Length is < 4 or > 63)
        {
            reason = "A slug must contain 4 to 63 characters.";
            return false;
        }
        if (normalized[0] is < 'a' or > 'z')
        {
            reason = "A slug must start with a letter.";
            return false;
        }
        if (normalized[^1] == '-')
        {
            reason = "A slug must end with a letter or digit.";
            return false;
        }

        var previousHyphen = false;
        foreach (var character in normalized)
        {
            var hyphen = character == '-';
            if (!(character is >= 'a' and <= 'z' or >= '0' and <= '9') && !hyphen ||
                hyphen && previousHyphen)
            {
                reason = hyphen && previousHyphen
                    ? "A slug cannot contain consecutive hyphens."
                    : "A slug may contain only lowercase letters, digits, and hyphens.";
                return false;
            }

            previousHyphen = hyphen;
        }

        if (rejectReserved && ReservedRoutes.Contains(normalized))
        {
            reason = "A slug cannot use a reserved route.";
            return false;
        }
        if (Uuid.TryParse(normalized, null, out _))
        {
            reason = "A slug cannot match a tenant_id.";
            return false;
        }

        return true;
    }
}
