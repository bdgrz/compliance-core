using System.Globalization;
using Badger.Features.Programs.Readers;
using Cntryl.Portia;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Exports.Commands;
using Badger.Features.Snapshots.Events;
using Badger.Features.Snapshots.Models;
using Badger.Features.Snapshots.Projections;
namespace Badger.Features.Snapshots.Readers;

sealed class CassieSnapshotDirectory(CassieProjectionDatabase database)
    : CassieProgramScopeRepository(database, "SnapshotDirectory", "snapshots"),
        ISnapshotDirectoryReader, ISnapshotDirectoryProjection
{
    public ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default)
    {
        if (domainEvent is not SnapshotFrozen frozen)
            throw new ArgumentException("The snapshot directory requires a frozen snapshot event.",
                nameof(domainEvent));
        return InsertValueAsync(
            new SnapshotView(frozen.TenantId, frozen.SnapshotId, frozen.RootSnapshotId,
                frozen.AmendsSnapshotId, frozen.ProgramId, frozen.Kind, 1,
                frozen.Manifest, frozen.CanonicalManifest, frozen.ContentSha256,
                frozen.AmendmentReason, frozen.ActorMemberId, frozen.ActorDisplay,
                frozen.FrozenAt), ct);
    }

    public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
        CancellationToken ct = default) =>
        base.LoadCheckpointAsync(new CheckpointIdentity("SnapshotDirectory",
            EventStreamPattern.ForPattern(tenantId.ToString(), "snapshots")), ct);

    public ValueTask<SnapshotView?> GetAsync(Uuid tenantId, Uuid snapshotId, CancellationToken ct = default) =>
        ReadAsync("scope_snapshots", tenantId, snapshotId.ToString(), ComplianceCoreJsonContext.Default.SnapshotView, ct);
    public ValueTask<Page<SnapshotView>> ListProgramAsync(Uuid tenantId, Uuid programId, int limit, string? cursor, CancellationToken ct = default) =>
        PageAsync("scope_snapshots", tenantId, programId.ToString(), limit, cursor, ComplianceCoreJsonContext.Default.SnapshotView, ct);
    ValueTask InsertValueAsync(SnapshotView value, CancellationToken ct) =>
        InsertAsync("scope_snapshots", value.TenantId, value.SnapshotId.ToString(), value.ProgramId.ToString(),
            value.FrozenAt.UtcTicks.ToString("D20", CultureInfo.InvariantCulture), value, ComplianceCoreJsonContext.Default.SnapshotView, ct);
}
