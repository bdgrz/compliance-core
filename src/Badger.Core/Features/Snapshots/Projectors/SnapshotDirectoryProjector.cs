using Cntryl.Portia;
using Badger.Features.Snapshots.Events;
using Badger.Features.Snapshots.Projections;
namespace Badger.Features.Snapshots.Projectors;

public sealed partial class SnapshotDirectoryProjector(ISnapshotDirectoryProjection projection)
    : IProjector,
      IProjectorHandler<SnapshotFrozen>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<SnapshotFrozen> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
