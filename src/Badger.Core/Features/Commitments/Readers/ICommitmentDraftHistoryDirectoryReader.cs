using Cntryl.Portia;
using Badger.Features.Commitments.Models;
using Badger.Features.Evidence.Models;
namespace Badger.Features.Commitments.Readers;

public interface ICommitmentDraftHistoryDirectoryReader
{
    ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
        CancellationToken ct = default);
    ValueTask<CommitmentDraftRevisionView?> GetRevisionAsync(Uuid tenantId, Uuid draftId,
        long revision, CancellationToken ct = default);
    ValueTask<Page<CommitmentDraftRevisionView>> ListRevisionsAsync(Uuid tenantId,
        Uuid draftId, int limit, string? cursor, CancellationToken ct = default);
}
