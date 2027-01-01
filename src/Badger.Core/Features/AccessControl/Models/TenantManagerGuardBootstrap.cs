using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessControl.Models;

/// <summary>
///     Builds the guard's compact contribution set from an authoritative source cut: every administrators-team
///     assignment read from the team-member streams, paired with the exact member episode and state of its member.
///     It runs only while the tenant's guard stream is empty; the first guard fact is appended at physical position
///     zero, so any concurrent admission that wins the append fences the cut and forces a fresh read. No directory
///     projection or boolean takes part.
/// </summary>
public sealed class TenantManagerGuardBootstrap(IDomainEventReader events, IAggregateReader reader, TimeProvider clock)
{
    /// <summary>Reads the cut and returns the contributions it proves.</summary>
    public async Task<GuardBaseline> BuildAsync(Uuid tenantId, CancellationToken ct)
    {
        var team = BuiltInRbac.AdministratorsTeamId(tenantId);
        var assignments = new Dictionary<Uuid, Assignment>();
        var pattern = EventStreamPattern.ForPattern(tenantId.ToString(), "rbac-team-members");
        await foreach (var record in events.ReadAsync(pattern, EventCursor.Start, ct).WithCancellation(ct)
                           .ConfigureAwait(false))
        {
            switch (record.Event)
            {
                case TeamMemberAssigned assigned when assigned.TeamId == team && assigned.TenantId == tenantId:
                    assignments[assigned.MemberId] = new Assignment(true, assigned.MembershipEpisodeId,
                        assignments.GetValueOrDefault(assigned.MemberId)?.Generation + 1 ?? 1);
                    break;
                case TeamMemberRemoved removed when removed.TeamId == team && removed.TenantId == tenantId &&
                                                   assignments.TryGetValue(removed.MemberId, out var current):
                    assignments[removed.MemberId] = current with { IsAssigned = false };
                    break;
            }
        }

        var contributions = new List<GuardBaselineContribution>();
        foreach (var (memberId, assignment) in assignments.Where(static pair => pair.Value.IsAssigned)
                     .OrderBy(static pair => pair.Key.ToString(), StringComparer.Ordinal))
        {
            ct.ThrowIfCancellationRequested();
            var member = await reader.HydrateAsync(Member.ForVerification(tenantId, memberId), ct).ConfigureAwait(false);
            if (member.MembershipEpisodeId != assignment.Episode || !member.IsRegistered && !member.IsDeprovisioned)
                continue;
            var reasons = new List<string>();
            if (member.IsDeprovisioned)
                reasons.Add(TenantManagerGuard.Deprovisioned);
            else if (member.IsSuspended)
                reasons.Add(TenantManagerGuard.Suspended);
            contributions.Add(new GuardBaselineContribution(memberId, assignment.Episode,
                RbacIds.TeamMember(tenantId, team, memberId), assignment.Generation, reasons));
        }

        return new GuardBaseline(contributions, clock.GetUtcNow());
    }

    sealed record Assignment(bool IsAssigned, Uuid Episode, long Generation);
}
