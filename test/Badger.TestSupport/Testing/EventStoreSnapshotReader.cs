using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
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
using Badger.Features.SourceFacts.Projections;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceFacts.Services;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Proofs.Models;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Workforce.Models;
namespace Badger.Tests.Testing;

/// <summary>
///     Fixed-cut reader over an in-memory event store that reports one frontier above every record it holds. It only
///     serves concrete resource selectors, because the store reads one stream at a time; the broker-shaped scans are
///     covered by the scripted stream client tests of the real reader.
/// </summary>
sealed class EventStoreSnapshotReader(IDomainEventReader events) : IAuthoritativeSnapshotReader
{
    public const ulong Frontier = EventStoreSourceFactResolver.GlobalBase * 10;

    public Task<SnapshotCapture> CaptureAsync(CancellationToken ct = default) => Task.FromResult(new SnapshotCapture(
        new AuthoritativeReadCut("stream://**", Frontier, DateTimeOffset.UnixEpoch), 1));

    public async Task<SnapshotReadResult> ReadAtAsync(SnapshotSelector selector, string tenantScope,
        AuthoritativeReadCut cut, SnapshotCursor? cursor = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(selector);
        if (cursor is not null && (cursor.Route != selector.Route || cursor.TenantScope != tenantScope ||
            cursor.CutWatermarkExclusive != cut.GlobalWatermarkExclusive))
            throw new SourceFactVerificationException("A cursor belongs to its original tenant, selector and cut.");
        var resource = selector.Resource ?? throw new SourceFactVerificationException(
            "The in-memory reader serves concrete resources only.");
        var stream = new EventStreamAddress(tenantScope, selector.Area, resource);
        var facts = new List<ResolvedSourceFact>();
        try
        {
            await foreach (var record in events.ReadAsync(stream, 0, ct))
            {
                if (record.Event.Metadata is { IsAudit: true })
                    continue;
                var global = EventStoreSourceFactResolver.GlobalBase + record.ResourceOffset;
                if (global >= cut.GlobalWatermarkExclusive)
                    break;
                facts.Add(SourceFactVerifier.Build(stream, record.ResourceOffset,
                    EventStoreSourceFactResolver.RealmBase + record.ResourceOffset, global, record.Event));
            }
        }
        catch (InvalidOperationException)
        {
            // The in-memory store reports an unknown stream this way: nothing is recorded below the cut.
        }

        return new SnapshotReadResult(facts, new SnapshotCursor(selector.Route, cut.GlobalWatermarkExclusive, null,
            cut.GlobalWatermarkExclusive, tenantScope, cut.GlobalWatermarkExclusive), true);
    }
}
