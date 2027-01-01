using Cntryl.Portia;
using Badger.Features.Workforce.Projections;
using Badger.Features.Snapshots.Models;
using Badger.Features.Workforce.Commands;
namespace Badger.Features.Workforce.Handlers;

public sealed class AmendWorkforceRosterSnapshotHandler(WorkforceRosterSnapshotter snapshotter)
    : IRequestHandler<AmendWorkforceRosterSnapshot, SnapshotRegistration>
{
    public ValueTask<Result<SnapshotRegistration>> HandleAsync(
        IRequestContext<AmendWorkforceRosterSnapshot> context, CancellationToken ct) =>
        snapshotter.FreezeAsync(context, context.Request.SnapshotId,
            context.Request.Reason ?? string.Empty, ct);
}
