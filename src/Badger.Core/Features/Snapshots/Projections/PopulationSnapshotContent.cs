using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.Snapshots.Models;
using Badger.Features.Snapshots.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Snapshots.Aggregates;
namespace Badger.Features.Snapshots.Projections;

/// <summary>
///     A frozen population snapshot with its verified rows, read from the immutable event source.
///     Reads fail closed: a missing, misplaced, or altered chunk, a storage manifest mismatch, or
///     a content identity mismatch is a conflict rather than partial content.
/// </summary>
public sealed record PopulationSnapshotContent(PopulationSnapshot Snapshot,
    IReadOnlyList<PopulationRow> Rows)
{
    public static async ValueTask<Result<PopulationSnapshotContent>> ReadAsync(
        IAggregateReader reader, Uuid tenantId, Uuid snapshotId, string kind, CancellationToken ct)
    {
        var snapshot = await reader.HydrateAsync(new PopulationSnapshot(tenantId, snapshotId), ct)
            .ConfigureAwait(false);
        if (!snapshot.IsFrozen || snapshot.Kind != kind)
            return Failure(RequestErrorKind.NotFound, "The snapshot was not found.");
        if (snapshot.StoredChunkCount == 0)
        {
            if (!snapshot.HasIntactContent)
                return Corrupt();
            SnapshotSourceCapture.Population(kind, snapshot.Rows, snapshot.ContentSha256!);
            return Result<PopulationSnapshotContent>.Success(new(snapshot, snapshot.Rows));
        }
        if (!snapshot.HasIntactIdentity || snapshot.Rows.Count != 0 ||
            snapshot.StoredChunkCount > PopulationSnapshotStorage.MaximumChunks)
            return Corrupt();

        var rows = new List<PopulationRow>((int)Math.Min(snapshot.RowCount, PopulationContentIdentity.MaximumRows));
        var chunks = new List<PopulationStorageChunk>(snapshot.StoredChunkCount);
        for (var index = 0; index < snapshot.StoredChunkCount; index++)
        {
            var chunk = await reader.HydrateAsync(
                new PopulationSnapshotChunk(tenantId, snapshotId, index), ct).ConfigureAwait(false);
            if (!chunk.IsIntact(kind) || chunk.Stored is not { } stored)
                return Corrupt();
            chunks.Add(new PopulationStorageChunk(index, rows.Count, stored.Rows.Count, 0,
                stored.ChunkSha256));
            rows.AddRange(stored.Rows);
        }
        var digest = PopulationContentIdentity.Compute(kind, rows);
        var intact = digest.IsSuccess && digest.Value.Sha256 == snapshot.ContentSha256 &&
               digest.Value.RowCount == snapshot.RowCount &&
               digest.Value.ChunkCount == snapshot.ChunkCount &&
               PopulationSnapshotStorage.ManifestSha256(kind, snapshot.RowCount, chunks) ==
               snapshot.StorageManifestSha256;
        if (!intact)
            return Corrupt();
        SnapshotSourceCapture.Population(kind, rows, snapshot.ContentSha256!);
        return Result<PopulationSnapshotContent>.Success(new(snapshot, rows));
    }

    static Result<PopulationSnapshotContent> Corrupt() =>
        Failure(RequestErrorKind.Conflict, "The stored snapshot failed integrity verification.");

    static Result<PopulationSnapshotContent> Failure(RequestErrorKind kind, string message) =>
        Result<PopulationSnapshotContent>.Failure(new RequestError(kind, message));
}
