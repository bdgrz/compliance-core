using Cntryl.Portia;
using Badger.Features.Workforce.Projections;
using Badger.Features.Snapshots.Models;
using Badger.Features.Workforce.Commands;
namespace Badger.Features.Workforce.Handlers;

public sealed class FreezeWorkforceRosterSnapshotHandler(WorkforceRosterSnapshotter snapshotter)
    : IRequestHandler<FreezeWorkforceRosterSnapshot, SnapshotRegistration>
{
    public ValueTask<Result<SnapshotRegistration>> HandleAsync(
        IRequestContext<FreezeWorkforceRosterSnapshot> context, CancellationToken ct) =>
        snapshotter.FreezeAsync(context, null, null, ct);
}
