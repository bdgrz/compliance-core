using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Queries;
using Badger.Features.Exports.Commands;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Handlers;

public sealed class GetServiceEngagementHistoryHandler(ServiceEngagementViews views)
    : IRequestHandler<GetServiceEngagementHistory, IReadOnlyList<ServiceEngagementView>>
{
    public async ValueTask<Result<IReadOnlyList<ServiceEngagementView>>> HandleAsync(
        IRequestContext<GetServiceEngagementHistory> context, CancellationToken ct) =>
        await views.HistoryAsync(context.Request.TenantId, context.Request.EngagementId, ct).ConfigureAwait(false)
            is { } history
            ? Result<IReadOnlyList<ServiceEngagementView>>.Success(history)
            : Result<IReadOnlyList<ServiceEngagementView>>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The client service engagement was not found."));
}
