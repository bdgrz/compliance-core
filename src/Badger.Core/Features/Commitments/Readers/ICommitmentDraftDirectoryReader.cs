using Cntryl.Portia;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Commitments.Models;
using Badger.Features.Evidence.Models;
namespace Badger.Features.Commitments.Readers;

public interface ICommitmentDraftDirectoryReader
{
    ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
        CancellationToken ct = default);
    ValueTask<CommitmentDraftView?> GetAsync(Uuid tenantId, Uuid draftId,
        CancellationToken ct = default);
    ValueTask<Page<CommitmentDraftView>> ListProgramAsync(Uuid tenantId, Uuid programId,
        int limit, string? cursor, CancellationToken ct = default);
    ValueTask<CommitmentDraftRevisionView?> GetRevisionAsync(Uuid tenantId, Uuid draftId,
        long revision, CancellationToken ct = default);
    ValueTask<CommitmentVersionView?> GetVersionAsync(Uuid tenantId, Uuid draftId,
        long version, CancellationToken ct = default);
    ValueTask<Page<CommitmentVersionView>> ListVersionsAsync(Uuid tenantId, Uuid draftId,
        int limit, string? cursor, CancellationToken ct = default);
    ValueTask<Page<CommitmentDecisionView>> ListDecisionsAsync(Uuid tenantId, Uuid draftId,
        int limit, string? cursor, CancellationToken ct = default);
    ValueTask<CommitmentDecisionView?> GetDecisionAsync(Uuid tenantId, Uuid draftId, Uuid decisionId,
        CancellationToken ct = default);
}
