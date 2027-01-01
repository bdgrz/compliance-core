using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Queries;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.Evidence.Authorizers;

sealed class EvidenceArtifactMetadataAuthorizer(EvidenceArtifactReadAccess access)
    : IRequestAuthorizer<GetEvidenceArtifactMetadata>
{
    public ValueTask<Result> AuthorizeAsync(IRequestContext<GetEvidenceArtifactMetadata> context, CancellationToken ct) =>
        access.RequireAsync(context, context.Request.TenantId, context.Request.ArtifactId, ct);
}
