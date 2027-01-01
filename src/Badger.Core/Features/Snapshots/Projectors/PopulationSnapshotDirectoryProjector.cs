using Cntryl.Portia;
using Badger.Features.Snapshots.Events;
using Badger.Features.Snapshots.Projections;
namespace Badger.Features.Snapshots.Projectors;

public sealed partial class PopulationSnapshotDirectoryProjector(
    IPopulationSnapshotDirectoryProjection projection)
    : IProjector,
      IProjectorHandler<PopulationSnapshotFrozen>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<PopulationSnapshotFrozen> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
