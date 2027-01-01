using System.Globalization;
using Badger.Features.Programs.Readers;
using Cntryl.Portia;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Exports.Commands;
using Badger.Features.Snapshots.Events;
using Badger.Features.Snapshots.Models;
using Badger.Features.Snapshots.Projections;
namespace Badger.Features.Snapshots.Readers;

sealed class CassiePopulationSnapshotDirectory(CassieProjectionDatabase database)
    : CassieProgramScopeRepository(database, "PopulationSnapshotDirectoryV2", "population-snapshots"),
        IPopulationSnapshotDirectoryReader, IPopulationSnapshotDirectoryProjection
{
    public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
        CancellationToken ct = default) =>
        base.LoadCheckpointAsync(new CheckpointIdentity("PopulationSnapshotDirectoryV2",
            EventStreamPattern.ForPattern(tenantId.ToString(), "population-snapshots")), ct);

    public ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default)
    {
        if (domainEvent is not PopulationSnapshotFrozen frozen)
            throw new ArgumentException("The population snapshot directory requires a frozen snapshot event.",
                nameof(domainEvent));
        return InsertValueAsync(
            new PopulationSnapshotSummary(frozen.TenantId, frozen.SnapshotId, frozen.RootSnapshotId,
                frozen.AmendsSnapshotId, frozen.Kind, frozen.RowCount, frozen.ContentSha256,
                frozen.AmendmentReason, frozen.FrozenBy, frozen.FrozenAt), ct);
    }

    public ValueTask<Page<PopulationSnapshotSummary>> ListAsync(Uuid tenantId, string kind, int limit, string? cursor, CancellationToken ct = default) =>
        PageAsync("population_snapshots", tenantId, kind, limit, cursor, ComplianceCoreJsonContext.Default.PopulationSnapshotSummary, ct);
    ValueTask InsertValueAsync(PopulationSnapshotSummary value, CancellationToken ct) =>
        InsertAsync("population_snapshots", value.TenantId, value.SnapshotId.ToString(), value.Kind,
            (long.MaxValue - value.FrozenAt.UtcTicks).ToString("D20", CultureInfo.InvariantCulture), value, ComplianceCoreJsonContext.Default.PopulationSnapshotSummary, ct);
}
