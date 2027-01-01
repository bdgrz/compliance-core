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

public sealed class GetServiceEngagementHandler(ServiceEngagementViews views)
    : IRequestHandler<GetServiceEngagement, ServiceEngagementView>
{
    public async ValueTask<Result<ServiceEngagementView>> HandleAsync(IRequestContext<GetServiceEngagement> context,
        CancellationToken ct) => await views.GetAsync(context.Request.TenantId, context.Request.EngagementId, ct)
            .ConfigureAwait(false) is { } engagement
        ? Result<ServiceEngagementView>.Success(engagement)
        : Result<ServiceEngagementView>.Failure(new RequestError(RequestErrorKind.NotFound,
            "The client service engagement was not found."));
}
