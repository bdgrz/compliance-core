using Cntryl.Portia;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Events;
using Badger.Features.AccessReviews.Projections;
namespace Badger.Features.AccessReviews.Projectors;

public sealed partial class AccessPopulationDirectoryProjector(
    IAccessPopulationDirectoryProjection projection)
    : IProjector,
        IProjectorHandler<AccessPopulationOpened>,
        IProjectorHandler<AccessPopulationFactsRecorded>,
        IProjectorHandler<AccessPopulationAccepted>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<AccessPopulationOpened> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<AccessPopulationFactsRecorded> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<AccessPopulationAccepted> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
