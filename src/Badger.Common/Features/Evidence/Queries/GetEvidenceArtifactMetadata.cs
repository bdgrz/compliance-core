using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Evidence.Queries;

[Discriminator("bdgrz.evidence.artifact.metadata.get", 1)]
public sealed record GetEvidenceArtifactMetadata(Uuid TenantId, Uuid ArtifactId)
    : IReadOnlyRequest, IRequest<EvidenceArtifactMetadataView>, ICallable;
