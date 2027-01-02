using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Models;
using Cntryl.Portia;

namespace Badger.Features.AccessControl.Services;

/// <summary>
///     Finds the team assignments and direct grants a retired membership episode still holds, from their own facts and
///     never from a directory, so a lagging projector cannot hide one.
/// </summary>
static class RetiredMembershipRelationships
{
    static readonly string[] Areas = ["rbac-team-members", "access-grants"];

    /// <summary>One cleanup command for each relationship of the episode that no later fact has closed.</summary>
    public static async ValueTask<IReadOnlyList<CleanupRetiredMembershipRelationship>> FindLiveAsync(
        IDomainEventReader events, Uuid tenantId, Uuid memberId, Uuid membershipEpisodeId, Uuid terminationEventId,
        CancellationToken ct)
    {
        var live = new Dictionary<EventStreamAddress, CleanupRetiredMembershipRelationship>();
        foreach (var area in Areas)
        {
            var pattern = EventStreamPattern.ForPattern(tenantId.ToString(), area);
            await foreach (var record in events.ReadAsync(pattern, EventCursor.Start, ct)
                               .WithCancellation(ct).ConfigureAwait(false))
            {
                switch (record.Event)
                {
                    case TeamMemberAssigned assigned when assigned.TenantId == tenantId &&
                        assigned.MemberId == memberId && assigned.MembershipEpisodeId == membershipEpisodeId:
                        live[record.Stream] = MemberRetirementEffects.Team(assigned, record.ResourceOffset,
                            terminationEventId);
                        break;
                    case AccessGrantIssued issued when issued.TenantId == tenantId &&
                        issued.Terms.Principal.Kind == AccessGrantPrincipalKind.Member &&
                        issued.Terms.Principal.Id == memberId && issued.MembershipEpisodeId == membershipEpisodeId:
                        live[record.Stream] = MemberRetirementEffects.Grant(issued, record.ResourceOffset,
                            terminationEventId);
                        break;
                    case TeamMemberAssigned or TeamMemberRemoved or AccessGrantRevoked:
                        live.Remove(record.Stream);
                        break;
                }
            }
        }

        return live.Values.ToArray();
    }
}
