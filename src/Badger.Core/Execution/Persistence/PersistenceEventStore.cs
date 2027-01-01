using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Criteria.Events;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.Tenants.Processes;
using Cntryl.Portia;
namespace Badger.Execution.Persistence;

/// <summary>Preflights every attributed envelope before the inner store can open an append session.</summary>
sealed class PersistenceEventStore(IEventStore inner, IDomainEventSerializer serializer)
    : IEventStore, IDomainEventNotifier
{
    public ValueTask AppendAsync(EventStreamAddress stream, ulong expectedStreamPosition,
        IReadOnlyList<DomainEvent> events, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(events);
        ct.ThrowIfCancellationRequested();
        DomainEvent[] pending = [.. events];
        var snapshots = new DomainEvent[pending.Length];
        for (var index = 0; index < pending.Length; index++)
        {
            ct.ThrowIfCancellationRequested();
            var envelope = serializer.Serialize(pending[index]);
            FitzFrameLimits.CheckEvent(stream, envelope.Length);
            if ((pending[index].GetType().Namespace == typeof(EditionLabelReserved).Namespace &&
                 pending[index] is not CriteriaTextOverlayEntryRevised) ||
                pending[index] is PlatformOperatorAccessGranted or PlatformOperatorAccessRevoked or
                    PlatformOperatorBootstrapAccessGranted or PlatformOperatorBootstrapCompleted or PlatformOperatorBootstrapGrantAndMarkAccepted or
                    PlatformOperatorPrimaryMarkAccepted or
                    PlatformOperatorPrimaryMarkFenced or PlatformOperatorPrimaryUnmarked or
                    PrimaryPlatformOperatorSeatReserved or PrimaryPlatformOperatorAppointed or
                    PrimaryPlatformOperatorSeatRefused or PrimaryPlatformOperatorSeatReleased or
                    PrimaryPlatformOperatorSeatVacated or AccessPolicyActivated)
                FitzFrameLimits.CheckSmallEvent(stream, envelope.Length);
            var snapshot = serializer.Deserialize(envelope);
            if (!serializer.Serialize(snapshot).Span.SequenceEqual(envelope.Span))
                throw new InvalidOperationException("A persisted event must preserve its canonical envelope through serialization.");
            snapshots[index] = snapshot;
        }
        return inner.AppendAsync(stream, expectedStreamPosition, snapshots, ct);
    }

    public IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamAddress stream, ulong fromOffset,
        CancellationToken ct) => inner.ReadAsync(stream, fromOffset, ct);

    public IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamPattern pattern, EventCursor cursor,
        CancellationToken ct) => inner.ReadAsync(pattern, cursor, ct);

    public ValueTask<IDomainEventSubscription> SubscribeAsync(EventStreamPattern pattern,
        CancellationToken ct = default) => inner is IDomainEventNotifier notifier
        ? notifier.SubscribeAsync(pattern, ct)
        : throw new NotSupportedException("The underlying event store does not support notifications.");
}
