using Cntryl.Portia;
using Badger.Features.FirmServices.Aggregates;
using Badger.Features.FirmServices.Commands;
using Badger.Features.FirmServices.Models;
using Badger.Features.FirmServices.Services;
using RecordNonattestServiceRequest = Badger.Features.FirmServices.Commands.RecordFirmNonattestService;
namespace Badger.Features.FirmServices.Handlers;

/// <summary>Invokes one service owner after current partner authority, including accepted retries.</summary>
sealed class RecordNonattestServiceHandler(IAggregateExecutor executor, FirmServicesAuthority authority, TimeProvider clock)
    : IRequestHandler<RecordNonattestServiceRequest, NonattestServiceRecordView>
{
    public async ValueTask<Result<NonattestServiceRecordView>> HandleAsync(IRequestContext<RecordNonattestServiceRequest> context,
        CancellationToken ct)
    {
        var actor = await authority.RequirePartnerAsync(context.Actor, "engagement_partner", ct).ConfigureAwait(false);
        if (!actor.IsSuccess)
            return Result<NonattestServiceRecordView>.Failure(actor.Error!);
        var request = context.Request;
        var at = clock.GetUtcNow();
        return await executor.ExecuteAsync(new NonattestServiceRecord(request.TenantId, request.RecordId, request.CommandId),
            owner =>
            {
                var result = owner.Record(request, actor.Value, at);
                return result.IsSuccess ? AggregateOutcome.Commit(result) : AggregateOutcome.Discard(result);
            }, context, ct).ConfigureAwait(false);
    }
}
