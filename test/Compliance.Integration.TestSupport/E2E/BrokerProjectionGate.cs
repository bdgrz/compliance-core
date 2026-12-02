using Cntryl.Portia;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.AuditPopulations.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Processes;
using Bdgrz.Compliance.Features.ControlMappings.History;
using Bdgrz.Compliance.Features.Controls.Contracts;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.Incidents.Rules;
using Bdgrz.Compliance.Features.NamedRecords.Contracts;
using Bdgrz.Compliance.Features.NamedRecords.Processes;
using Bdgrz.Compliance.Features.NativeOperations.History;
using Bdgrz.Compliance.Features.Operations.History;
using Bdgrz.Compliance.Features.Operations.Models;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Programs.Readers;
using Bdgrz.Compliance.Features.Providers.History;
using Bdgrz.Compliance.Features.Providers.Rules;
using Bdgrz.Compliance.Features.Readiness.Rules;
using Bdgrz.Compliance.Features.Remediation.Processes;
using Bdgrz.Compliance.Features.Retention.Models;
using Bdgrz.Compliance.Features.SourceFacts.Models;
using Bdgrz.Compliance.Features.SourceFacts.Rules;
using Bdgrz.Compliance.Features.SystemDescription.Projections;
using Bdgrz.Compliance.Features.Tenants.Models;
using Bdgrz.Compliance.Features.Tenants.Processes;
using Bdgrz.Compliance.Tests.Features.AccessControl.Tests;
using Bdgrz.Compliance.Features.AccessControl.Aggregates;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
namespace Bdgrz.Compliance.Tests.E2E;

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
