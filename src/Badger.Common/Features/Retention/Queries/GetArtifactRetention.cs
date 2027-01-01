using Cntryl.Portia;
using Badger.Features.Retention.Contracts;
using Badger.Features.Retention.Models;
namespace Badger.Features.Retention.Queries;

[Discriminator("bdgrz.artifact_retention.get", 1)]
public sealed record GetArtifactRetention(Uuid TenantId, string SourceKind, Uuid SourceId, long? MinimumRevision = null)
    : IReadOnlyRequest, IRequest<ArtifactRetentionView>, IArtifactRetentionAdminRequest, ICallable;
