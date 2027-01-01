using Cntryl.Portia;
using Badger.Features.FirmServices.Aggregates;
using Badger.Features.FirmServices.Commands;
using Badger.Features.FirmServices.Models;
using Badger.Features.FirmServices.Services;
namespace Badger.Features.FirmServices.Handlers;

/// <summary>Quality-management partners govern mutable drafts and immutable ratified versions.</summary>
sealed class RatifyIndependenceRuleSetHandler(IAggregateExecutor executor,
    FirmServicesAuthority authority, TimeProvider clock) : IRequestHandler<RatifyIndependenceRuleSet, IndependenceRuleSetView>
{
    public async ValueTask<Result<IndependenceRuleSetView>> HandleAsync(IRequestContext<RatifyIndependenceRuleSet> context,
        CancellationToken ct)
    {
        var actor = await authority.RequirePartnerAsync(context.Actor, "quality_management_partner", ct).ConfigureAwait(false);
        if (!actor.IsSuccess)
            return Result<IndependenceRuleSetView>.Failure(actor.Error!);
        var request = context.Request;
        var at = clock.GetUtcNow();
        return await executor.ExecuteAsync(new IndependenceRuleSet(request.Version, request.CommandId), owner =>
        {
            var result = owner.Ratify(request, actor.Value, at);
            return result.IsSuccess ? AggregateOutcome.Commit(result) : AggregateOutcome.Discard(result);
        }, context, ct).ConfigureAwait(false);
    }
}
