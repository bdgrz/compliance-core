using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Services;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Models;
using Badger.Features.Work.Queries;
using Badger.Features.Work.Readers;
namespace Badger.Features.Work.Handlers;

/// <summary>Reads the durable digest dispatch ledger without exposing message or transport data.</summary>
public sealed class GetWorkDigestDispatchStatusHandler(WorkDigestHistoryReader histories)
    : IRequestHandler<GetWorkDigestDispatchStatus, WorkDigestDispatchStatusView>
{
    public ValueTask<Result<WorkDigestDispatchStatusView>> HandleAsync(
        IRequestContext<GetWorkDigestDispatchStatus> context, CancellationToken ct) =>
        WorkDigestSourceFailures.ClassifyAsync(() => HandleCoreAsync(context, ct));

    async ValueTask<Result<WorkDigestDispatchStatusView>> HandleCoreAsync(
        IRequestContext<GetWorkDigestDispatchStatus> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.TenantId == Uuid.Empty || request.MemberId == Uuid.Empty)
            return Result<WorkDigestDispatchStatusView>.Failure(new RequestError(
                RequestErrorKind.Validation, "The work digest dispatch scope is incomplete."));

        var dispatch = await histories.ReadDispatchAsync(request.TenantId, request.MemberId, ct).ConfigureAwait(false);
        return Result<WorkDigestDispatchStatusView>.Success(dispatch.Read(request.WeekOf));
    }
}
