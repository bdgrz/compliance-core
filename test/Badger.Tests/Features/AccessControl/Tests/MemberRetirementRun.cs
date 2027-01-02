using Badger.Features.AccessControl.Handlers;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Cntryl.Portia;

namespace Badger.Tests.Features.AccessControl.Tests;

/// <summary>Finishes one retired episode the way its reactor does: one command per live relationship, then completion.</summary>
static class MemberRetirementRun
{
    public static async Task<Result> FinishAsync(MemberAuthorityCleanup cleanup, IDomainEventReader events,
        MembershipTerminationProof proof, CancellationToken ct)
    {
        var relationships = await RetiredMembershipRelationships.FindLiveAsync(events, proof.TenantId, proof.MemberId,
            proof.MembershipEpisodeId, proof.EventId, ct);
        foreach (var relationship in relationships)
        {
            var closed = await new CleanupRetiredMembershipRelationshipHandler(cleanup).HandleAsync(
                new RequestContext<CleanupRetiredMembershipRelationship>(relationship, RequestActor.System), ct);
            if (!closed.IsSuccess)
                return closed;
        }

        return await new CompleteMemberRetirementHandler(cleanup).HandleAsync(
            new RequestContext<CompleteMemberRetirement>(MemberRetirementEffects.Complete(proof), RequestActor.System), ct);
    }
}
