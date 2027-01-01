using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
namespace Badger.Features.AccessControl.Reactors;

public sealed partial class RetiredTeamAssignmentReactor(IRequestBus bus,
    IAggregateReader reader)
    : IReactor,
      IReactorHandler<TeamMemberAssigned>
{
    public async ValueTask<Result> HandleAsync(IReactorContext<TeamMemberAssigned> context, CancellationToken ct)
    {
        var source = context.Trigger;
        if (context.Source.Stream != new TeamMember(source.TenantId, source.TeamId, source.MemberId).Stream)
            throw new InvalidOperationException("Team cleanup requires its exact assignment source.");
        var member = await reader.HydrateAsync(Member.ForVerification(source.TenantId, source.MemberId,
            source.MembershipEpisodeId), ct).ConfigureAwait(false);
        if (member.TerminationProof is not { } proof)
        {
            if (member.IsRegistered && member.MembershipEpisodeId == source.MembershipEpisodeId)
                return Result.Success;
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                "Membership retirement authority is not available yet.", isTransient: true));
        }
        var request = MemberRetirementEffects.Team(source, context.Source.ResourceOffset, proof.EventId);
        var reactionOutcome1 = await bus.SendAsync(request, context, ct).ConfigureAwait(false);
        if (!reactionOutcome1.IsSuccess)
            return reactionOutcome1;
        return Result.Success;
    }
}
