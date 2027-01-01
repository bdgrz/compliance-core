using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Readiness.Models;
using Badger.Features.Snapshots.Models;
namespace Badger.Features.Snapshots.Readers;

public interface IPopulationSnapshotDirectoryReader
{
    ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
        CancellationToken ct = default);

    /// <summary>Lists one kind's snapshots, newest frozen first.</summary>
    ValueTask<Page<PopulationSnapshotSummary>> ListAsync(Uuid tenantId, string kind, int limit,
        string? cursor, CancellationToken ct = default);
}
