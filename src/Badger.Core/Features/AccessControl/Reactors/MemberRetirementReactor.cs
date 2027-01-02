using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
namespace Badger.Features.AccessControl.Reactors;

/// <summary>
///     Closes what a retired membership episode still holds, one command per relationship, and then opens the member to
///     a new episode. Discovery skips relationships that are already closed, so a resumed reaction repeats no finished
///     work.
/// </summary>
public sealed partial class MemberRetirementReactor(IRequestBus bus, IDomainEventReader events)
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
        var relationships = await RetiredMembershipRelationships.FindLiveAsync(events, source.TenantId,
            source.MemberId, source.MembershipEpisodeId, source.Metadata.EventId, ct).ConfigureAwait(false);
        foreach (var relationship in relationships)
        {
            var closed = await bus.SendAsync(relationship, context, ct).ConfigureAwait(false);
            if (!closed.IsSuccess)
                return closed;
        }

        return await bus.SendAsync(new CompleteMemberRetirement(source.TenantId, source.MemberId,
            source.MembershipEpisodeId, source.Metadata.EventId, MemberRetirementEffects.CompletionId(
                source.Metadata.EventId, source.MemberId, source.MembershipEpisodeId)), context, ct).ConfigureAwait(false);
    }
}
