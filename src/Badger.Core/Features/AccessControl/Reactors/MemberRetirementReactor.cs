using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
namespace Badger.Features.AccessControl.Reactors;

public sealed partial class MemberRetirementReactor(IRequestBus bus)
    : IReactor,
      IReactorHandler<MemberDeprovisioned>
{
    public async ValueTask<Result> HandleAsync(IReactorContext<MemberDeprovisioned> context, CancellationToken ct)
    {
        var source = context.Trigger;
        if (context.Source.Stream != new Member(source.TenantId, source.UserId).Stream ||
            source.MemberId != RbacIds.Member(source.TenantId, source.UserId) || source.Metadata.IsAudit ||
            context.Source.ResourceOffset != source.Metadata.AggregateVersion - 1)
            throw new InvalidOperationException("Retirement recovery requires its exact authoritative member source.");
        var request = new CompleteMemberRetirement(source.TenantId, source.MemberId, source.MembershipEpisodeId,
            source.Metadata.EventId, MemberRetirementEffects.CompletionId(source.Metadata.EventId,
                source.MemberId, source.MembershipEpisodeId));
        var reactionOutcome1 = await bus.SendAsync(request, context, ct).ConfigureAwait(false);
        if (!reactionOutcome1.IsSuccess)
            return reactionOutcome1;
        return Result.Success;
    }
}
