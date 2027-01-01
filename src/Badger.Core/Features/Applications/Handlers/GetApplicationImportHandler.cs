using Cntryl.Portia;
using Badger.Features.Applications.Services;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Queries;
namespace Badger.Features.Applications.Handlers;

public sealed class GetApplicationImportHandler(ApplicationImportReadConsistency consistency)
    : IRequestHandler<GetApplicationImport, ApplicationImportView>
{
    public ValueTask<Result<ApplicationImportView>> HandleAsync(
        IRequestContext<GetApplicationImport> context, CancellationToken ct) =>
        consistency.GetFreshAsync(context.Request.TenantId, context.Request.BatchId,
            context.Request.MinimumRevision, ct);
}
