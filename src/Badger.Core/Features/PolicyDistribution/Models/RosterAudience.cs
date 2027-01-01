using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Policies.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Events;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Commands;
using Badger.Features.Workforce.Models;
namespace Badger.Features.PolicyDistribution.Models;

/// <summary>
///     The audience a rule selects from one frozen roster snapshot, plus every person with a
///     current work relationship so removals can be explained as movers or leavers.
/// </summary>
public sealed record RosterAudience(IReadOnlyDictionary<Uuid, RosterMatch> Matching,
    IReadOnlySet<Uuid> Present)
{
    public static RosterAudience Evaluate(WorkforceRosterSnapshotView roster, string kind,
        IReadOnlyList<string> teams)
    {
        ArgumentNullException.ThrowIfNull(roster);
        var names = roster.People.ToDictionary(static person => person.PersonId,
            static person => person.DisplayName);
        var matching = new Dictionary<Uuid, RosterMatch>();
        var present = new HashSet<Uuid>();
        foreach (var relationship in roster.WorkRelationships
                     .OrderBy(static relationship => relationship.SourceWorkerId,
                         StringComparer.Ordinal))
        {
            if (PolicyAudience.IsCurrent(relationship, DateOnly.FromDateTime(roster.FrozenAt.UtcDateTime)))
                present.Add(relationship.PersonId);
            if (!PolicyAudience.Matches(kind, teams, relationship, DateOnly.FromDateTime(roster.FrozenAt.UtcDateTime)))
                continue;
            var name = names.GetValueOrDefault(relationship.PersonId) ?? "Unknown person";
            matching[relationship.PersonId] = matching.TryGetValue(relationship.PersonId,
                out var existing) && existing.StartDate >= relationship.StartDate
                ? existing
                : new RosterMatch(relationship.PersonId, name, relationship.WorkerType,
                    relationship.Department, relationship.StartDate);
        }
        return new RosterAudience(matching, present);
    }
}
