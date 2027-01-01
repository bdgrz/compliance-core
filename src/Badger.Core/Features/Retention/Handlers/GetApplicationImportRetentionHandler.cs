using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.Retention.Services;
using Badger.Features.Retention.Models;
using Badger.Features.Retention.Queries;
namespace Badger.Features.Retention.Handlers;

sealed class GetApplicationImportRetentionHandler(ArtifactRetentionRead read) : IRequestHandler<GetApplicationImportRetention, ArtifactRetentionView>
{
    public ValueTask<Result<ArtifactRetentionView>> HandleAsync(IRequestContext<GetApplicationImportRetention> context, CancellationToken ct)
    {
        var request = context.Request;
        return read.GetAsync(request.TenantId, "application_import", request.BatchId, request.MinimumRevision, ct);
    }
}
