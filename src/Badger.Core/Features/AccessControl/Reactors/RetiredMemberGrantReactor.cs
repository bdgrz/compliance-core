using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.AccessControl.Reactors;

public sealed partial class RetiredMemberGrantReactor(IRequestBus bus,
    IAggregateReader reader)
    : IReactor,
      IReactorHandler<AccessGrantIssued>
{
    public async ValueTask<Result> HandleAsync(IReactorContext<AccessGrantIssued> context, CancellationToken ct)
    {
        if (context.Trigger.Terms.Principal.Kind != AccessGrantPrincipalKind.Member)
            return Result.Success;
        var source = context.Trigger;
        if (context.Source.Stream != new AccessGrant(source.TenantId, source.GrantId).Stream)
            throw new InvalidOperationException("Grant cleanup requires its exact issued source.");
        var episodeId = source.MembershipEpisodeId ?? Uuid.Empty;
        if (episodeId == Uuid.Empty)
            throw new InvalidOperationException("A member grant requires its exact membership episode.");
        var member = await reader.HydrateAsync(Member.ForVerification(source.TenantId, source.Terms.Principal.Id,
            episodeId), ct).ConfigureAwait(false);
        if (member.TerminationProof is not { } proof)
        {
            if (member.IsRegistered && member.MembershipEpisodeId == episodeId)
                return Result.Success;
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                "Membership retirement authority is not available yet.", isTransient: true));
        }
        var request = MemberRetirementEffects.Grant(source, context.Source.ResourceOffset, proof.EventId);
        var reactionOutcome1 = await bus.SendAsync(request, context, ct).ConfigureAwait(false);
        if (!reactionOutcome1.IsSuccess)
            return reactionOutcome1;
        return Result.Success;
    }
}
