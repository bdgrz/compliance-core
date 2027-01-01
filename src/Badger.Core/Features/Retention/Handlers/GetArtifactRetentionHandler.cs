using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.Retention.Services;
using Badger.Features.Retention.Models;
using Badger.Features.Retention.Queries;
namespace Badger.Features.Retention.Handlers;

sealed class GetArtifactRetentionHandler(ArtifactRetentionRead read) : IRequestHandler<GetArtifactRetention, ArtifactRetentionView>
{
    public ValueTask<Result<ArtifactRetentionView>> HandleAsync(IRequestContext<GetArtifactRetention> context, CancellationToken ct)
    {
        var request = context.Request;
        return read.GetAsync(request.TenantId, request.SourceKind, request.SourceId, request.MinimumRevision, ct);
    }
}
