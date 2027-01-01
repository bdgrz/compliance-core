using Cntryl.Portia;
using Badger.Features.Criteria.Readers;
using Badger.Features.Criteria.Aggregates;
using Badger.Features.Criteria.Events;
using Badger.Features.Criteria.Projections;
namespace Badger.Features.Criteria.Projectors;

public sealed partial class CriteriaTextOverlayDirectoryProjector(
    ICriteriaTextOverlayDirectoryProjection projection)
    : IProjector,
    IProjectorHandler<CriteriaTextOverlayEntryRevised>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<CriteriaTextOverlayEntryRevised> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
