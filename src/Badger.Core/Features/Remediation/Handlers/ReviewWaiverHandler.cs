using Cntryl.Portia;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Commands;
using Badger.Features.Remediation.Services;
namespace Badger.Features.Remediation.Handlers;

public sealed class ReviewWaiverHandler(IAggregateExecutor executor, TimeProvider clock) : IRequestHandler<ReviewWaiver>
{
    public async ValueTask<Result> HandleAsync(IRequestContext<ReviewWaiver> context, CancellationToken ct)
    {
        if (WaiverActors.PersonalReviewError(context) is { } transportError)
            return transportError;
        var request = context.Request;
        var actor = WaiverActors.Member(context.Actor, request.TenantId);
        if (!actor.IsSuccess)
            return Result.Failure(actor.Error);
        var now = clock.GetUtcNow();
        return await executor.ExecuteAsync(new Waiver(request.TenantId, request.WaiverId),
            waiver => AggregateOutcome.CommitOnSuccess(waiver.Review(request, actor.Value, now)), context, ct)
            .ConfigureAwait(false);
    }
}
