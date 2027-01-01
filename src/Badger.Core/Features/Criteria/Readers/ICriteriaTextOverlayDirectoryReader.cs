using Cntryl.Portia;
using Badger.Features.Criteria.Models;
namespace Badger.Features.Criteria.Readers;

interface ICriteriaTextOverlayDirectoryReader
{
    ValueTask<Result<IReadOnlyDictionary<string, CriteriaTextOverlayRevision>>> GetManyAsync(
        Uuid tenantId, Uuid editionId, IReadOnlyList<string> identifiers,
        CancellationToken ct = default);

    ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
        CancellationToken ct = default);
}
