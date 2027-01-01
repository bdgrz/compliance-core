using Cntryl.Portia;
using Badger.Features.Boundaries.Services;
using Badger.Features.Boundaries.Models;
using Badger.Features.Boundaries.Queries;
namespace Badger.Features.Boundaries.Handlers;

public sealed class PreviewBoundaryImpactHandler(BoundaryImpactService service)
    : IRequestHandler<PreviewBoundaryImpact, BoundaryImpactPreview>
{
    public ValueTask<Result<BoundaryImpactPreview>> HandleAsync(
        IRequestContext<PreviewBoundaryImpact> context, CancellationToken ct) =>
        service.PreviewAsync(context.Request, ct);
}
