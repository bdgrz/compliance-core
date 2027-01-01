using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Events;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Work.Commands;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Policies.Rules;

/// <summary>
///     The M0-D12 audience rules. Audiences are sets of workforce people, never platform members,
///     and are never inferred from application access, platform teams, or the IdP.
/// </summary>
public static class PolicyAudience
{
    public const string CoreSecurity = "core_security";
    public const string RoleTargeted = "role_targeted";

    public static string? Validate(string? kind, IReadOnlyList<string>? teams)
    {
        var clean = CleanTeams(teams);
        return kind switch
        {
            CoreSecurity when clean.Count == 0 => null,
            CoreSecurity => "A core_security audience names no roster teams.",
            RoleTargeted when clean.Count is >= 1 and <= 50 &&
                              clean.All(static team => team.Length <= 200) => null,
            RoleTargeted => "A role_targeted audience names 1 to 50 roster teams of at most 200 characters.",
            _ => "The audience kind must be core_security or role_targeted.",
        };
    }

    public static IReadOnlyList<string> CleanTeams(IReadOnlyList<string>? teams) =>
        (teams ?? []).Where(static team => !string.IsNullOrWhiteSpace(team))
        .Select(static team => team.Trim())
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray();

    /// <summary>
    ///     Whether a frozen work relationship is in the audience. <c>core_security</c> covers every
    ///     current employee and contractor; <c>role_targeted</c> covers every current worker whose
    ///     roster team (department) is named.
    /// </summary>
    public static bool IsCurrent(FrozenWorkRelationship relationship, DateOnly? asOf = null) =>
        relationship.LifecycleStatus is "active" or "on_leave" &&
        (asOf is null || relationship.StartDate <= asOf.Value);

    public static bool Matches(string kind, IReadOnlyList<string> teams,
        FrozenWorkRelationship relationship, DateOnly? asOf = null)
    {
        ArgumentNullException.ThrowIfNull(relationship);
        if (!IsCurrent(relationship, asOf))
            return false;
        return kind == CoreSecurity
            ? relationship.WorkerType is "employee" or "contractor"
            : relationship.Department is { } department &&
              teams.Contains(department.Trim(), StringComparer.OrdinalIgnoreCase);
    }
}
