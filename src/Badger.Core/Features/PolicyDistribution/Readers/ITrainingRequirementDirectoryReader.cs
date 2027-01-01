using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.PolicyDistribution.Models;
namespace Badger.Features.PolicyDistribution.Readers;

public interface ITrainingRequirementDirectoryReader
{
    ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId, CancellationToken ct = default);

    /// <summary>The program's requirements at their latest version, ordered by identifier.</summary>
    ValueTask<Page<TrainingRequirementView>> ListProgramAsync(Uuid tenantId, Uuid programId, int limit,
        string? cursor, CancellationToken ct = default);
}
