using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Readers;

public interface IWorkforceObservationResolutionReader
{
    ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
        CancellationToken ct = default);
    /// <summary>Returns the closures that exist among the given observations of one tenant.</summary>
    ValueTask<IReadOnlyDictionary<Uuid, WorkforceObservationResolutionView>> GetManyAsync(
        Uuid tenantId, IReadOnlyCollection<Uuid> observationIds, CancellationToken ct = default);
}
