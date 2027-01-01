using Cntryl.Portia;
using Badger.Features.Boundaries.Contracts;
using Badger.Features.Boundaries.Models;
namespace Badger.Features.Boundaries.Queries;

[Discriminator("bdgrz.boundary.impact.preview", 1)]
public sealed record PreviewBoundaryImpact(Uuid TenantId, Uuid BoundaryId,
    Uuid DraftVersionId, long ExpectedRevision)
    : IReadOnlyRequest, IRequest<BoundaryImpactPreview>, IBoundaryProgramReadRequest, ICallable;
