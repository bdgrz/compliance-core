using Cntryl.Portia;
using Badger.Features.Snapshots.Models;
namespace Badger.Features.Snapshots.Readers;

public interface ISnapshotDirectoryReader
{
    ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
        CancellationToken ct = default);
    ValueTask<SnapshotView?> GetAsync(Uuid tenantId, Uuid snapshotId,
        CancellationToken ct = default);
    ValueTask<Page<SnapshotView>> ListProgramAsync(Uuid tenantId, Uuid programId,
        int limit, string? cursor, CancellationToken ct = default);
}
