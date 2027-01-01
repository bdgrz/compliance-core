using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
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
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Testing;

/// <summary>
///     An in-memory event store that runs one action right after a chosen area scan completes, so a test can append
///     a newer fact between a reactor's source scan and the commands it sends from that scan.
/// </summary>
sealed class ScanHookEventStore : IEventStore
{
    readonly InMemoryEventStore _inner = new();
    EventStreamPattern? _pattern;
    Func<Task>? _afterScan;

    /// <summary>Runs <paramref name="action" /> once, after the next complete scan of <paramref name="pattern" />.</summary>
    public void AfterNextScan(EventStreamPattern pattern, Func<Task> action)
    {
        _pattern = pattern;
        _afterScan = action;
    }

    public IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamAddress stream, ulong offset,
        CancellationToken ct) => _inner.ReadAsync(stream, offset, ct);

    public async IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamPattern pattern, EventCursor cursor,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        await foreach (var record in _inner.ReadAsync(pattern, cursor, ct))
            yield return record;
        if (_afterScan is { } action && pattern == _pattern)
        {
            _afterScan = null;
            await action();
        }
    }

    public ValueTask AppendAsync(EventStreamAddress stream, ulong expectedStreamPosition,
        IReadOnlyList<DomainEvent> events, CancellationToken ct = default) =>
        _inner.AppendAsync(stream, expectedStreamPosition, events, ct);
}
