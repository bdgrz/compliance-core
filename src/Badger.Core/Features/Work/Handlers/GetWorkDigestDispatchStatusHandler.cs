using Badger.Features.Work.Aggregates;
using Badger.Features.Work.Models;
using Badger.Features.Work.Queries;
using Cntryl.Portia;

namespace Badger.Features.Work.Handlers;

/// <summary>Reads the durable outcome of one member-week digest without exposing message or transport data.</summary>
public sealed class GetWorkDigestDispatchStatusHandler(IAggregateReader reader)
    : IRequestHandler<GetWorkDigestDispatchStatus, WorkDigestDispatchStatusView>
{
    public async ValueTask<Result<WorkDigestDispatchStatusView>> HandleAsync(
        IRequestContext<GetWorkDigestDispatchStatus> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.TenantId == Uuid.Empty || request.MemberId == Uuid.Empty || !WeeklyWorkDigest.IsWeek(request.WeekOf))
            return Result<WorkDigestDispatchStatusView>.Failure(new RequestError(RequestErrorKind.Validation,
                "A digest status needs its tenant, member and the Monday of its week."));
        var digest = await reader.HydrateAsync(new WeeklyWorkDigest(request.TenantId, request.MemberId, request.WeekOf), ct)
            .ConfigureAwait(false);
        return Result<WorkDigestDispatchStatusView>.Success(digest.Read());
    }
}
