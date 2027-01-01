using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Readers;

public interface IWorkforceObservationDirectoryReader
{
    ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
        CancellationToken ct = default);
    ValueTask<Page<WorkforceObservationView>> ListAsync(Uuid tenantId, string? kind, int limit,
        string? cursor, CancellationToken ct = default);
    ValueTask<WorkforceObservationView?> GetAsync(Uuid tenantId, Uuid observationId,
        CancellationToken ct = default);
    /// <summary>Whether a person has an active employee or contractor relationship in this tenant.</summary>
    ValueTask<bool> HasActiveInternalRelationshipAsync(Uuid tenantId, Uuid personId,
        CancellationToken ct = default);
    /// <summary>Returns the lifecycle status of every recorded relationship of one person.</summary>
    ValueTask<IReadOnlyList<string>> ListRelationshipStatusesAsync(Uuid tenantId, Uuid personId,
        CancellationToken ct = default);
}
