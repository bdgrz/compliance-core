using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.E2E;

/// <summary>
/// Observes durable source events and a projector checkpoint on the same stream pattern.
/// Event cursors are opaque, so the gate checks whether required event IDs remain after
/// the projector's committed cursor instead of comparing cursor strings.
/// </summary>
sealed class BrokerProjectionGate(IDomainEventReader events, IProjectionStore store,
    CheckpointIdentity identity)
{
    EventCursor _sourceCursor = EventCursor.Start;

    internal async ValueTask<IReadOnlyList<DomainEventRecord>> ReadNewEventsAsync(
        CancellationToken ct = default)
    {
        var records = new List<DomainEventRecord>();
        await foreach (var record in events.ReadAsync(identity.Pattern, _sourceCursor, ct)
                           .WithCancellation(ct))
        {
            records.Add(record);
            _sourceCursor = record.NextCursor;
        }

        return records;
    }

    internal async ValueTask<(ProjectionCheckpoint Checkpoint, bool Reached)> ObserveAsync(
        IReadOnlySet<Uuid> requiredEventIds, CancellationToken ct = default)
    {
        var checkpoint = await store.LoadCheckpointAsync(identity, ct);
        if (requiredEventIds.Count == 0)
            return (checkpoint, false);

        await foreach (var record in events.ReadAsync(identity.Pattern, checkpoint.Cursor, ct)
                           .WithCancellation(ct))
        {
            if (requiredEventIds.Contains(record.Event.Metadata.EventId))
                return (checkpoint, false);
        }

        return (checkpoint, true);
    }

    internal IAsyncEnumerable<DomainEventRecord> ReadPendingAsync(
        ProjectionCheckpoint checkpoint, CancellationToken ct = default) =>
        events.ReadAsync(identity.Pattern, checkpoint.Cursor, ct);
}
