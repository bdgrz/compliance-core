using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Retention.Contracts;
using Badger.Features.Retention.Models;
namespace Badger.Features.Retention.Queries;

[Discriminator("bdgrz.artifact_retention.legal_holds.list", 1)]
public sealed record ListArtifactLegalHolds(Uuid TenantId, string SourceKind, Uuid SourceId, int? Limit = null,
    string? Cursor = null, long? MinimumRevision = null)
    : IReadOnlyRequest, IRequest<Page<ArtifactLegalHoldView>>, IArtifactRetentionAdminRequest, ICallable;
