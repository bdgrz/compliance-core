using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.ControlMappings.Models;
namespace Badger.Features.ControlMappings.Readers;

public interface IControlMappingDirectoryReader
{
    ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
        CancellationToken ct = default);

    ValueTask<Page<ControlCriterionMappingView>> ListProgramAsync(Uuid tenantId, Uuid programId,
        int limit, string? cursor, CancellationToken ct = default);
}
