using System.Globalization;
using Badger.Features.Boundaries.Models;
using Badger.Features.Boundaries.Readers;
using Cntryl.Portia;

namespace Badger.Tests.Features.Commitments.Tests;

/// <summary>Lists many boundaries of one program, where only the very last one names a commitment in its approved scope.</summary>
sealed class LargeProgramBoundaryDirectory(int count) : IBoundaryDirectoryReader
{
    static readonly DateTimeOffset At = new(2026, 9, 1, 12, 0, 0, TimeSpan.Zero);

    public Uuid CommitmentId { get; set; }

    public Uuid LastBoundaryId { get; } = Uuid.CreateVersion4();

    public ValueTask<Page<BoundaryView>> ListProgramAsync(Uuid tenantId, Uuid programId, int limit, string? cursor,
        CancellationToken ct = default)
    {
        var start = cursor is null ? 0 : int.Parse(cursor, CultureInfo.InvariantCulture);
        var end = Math.Min(start + limit, count);
        var items = Enumerable.Range(start, end - start)
            .Select(index => index == count - 1
                ? Last(tenantId, programId)
                : new BoundaryView(tenantId, Uuid.CreateVersion4(), programId, null, null, null));
        return ValueTask.FromResult(new Page<BoundaryView>([.. items],
            end == count ? null : end.ToString(CultureInfo.InvariantCulture)));
    }

    public ValueTask<BoundaryView?> GetAsync(Uuid tenantId, Uuid boundaryId, CancellationToken ct = default) =>
        ValueTask.FromResult<BoundaryView?>(null);

    public ValueTask<BoundaryVersionView?> GetVersionAsync(Uuid tenantId, Uuid boundaryId, Uuid versionId,
        CancellationToken ct = default) => ValueTask.FromResult<BoundaryVersionView?>(null);

    public ValueTask<Page<BoundaryVersionView>?> ListVersionsAsync(Uuid tenantId, Uuid boundaryId, int limit,
        string? cursor, CancellationToken ct = default) => ValueTask.FromResult<Page<BoundaryVersionView>?>(null);

    public ValueTask<BoundaryVersionView?> GetEffectiveVersionAsync(Uuid tenantId, Uuid boundaryId,
        DateOnly effectiveOn, CancellationToken ct = default) => ValueTask.FromResult<BoundaryVersionView?>(null);

    public ValueTask<BoundaryDecisionView?> GetDecisionAsync(Uuid tenantId, Uuid boundaryId, Uuid decisionId,
        CancellationToken ct = default) => ValueTask.FromResult<BoundaryDecisionView?>(null);

    public ValueTask<Page<BoundaryDecisionView>?> ListDecisionsAsync(Uuid tenantId, Uuid boundaryId, int limit,
        string? cursor, CancellationToken ct = default) => ValueTask.FromResult<Page<BoundaryDecisionView>?>(null);

    public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId, CancellationToken ct = default) =>
        ValueTask.FromResult(ProjectionCheckpoint.Start);

    BoundaryView Last(Uuid tenantId, Uuid programId) => new(tenantId, LastBoundaryId, programId, null,
        new BoundaryVersionView(tenantId, LastBoundaryId, programId, Uuid.CreateVersion4(), 1,
            new BoundaryContent("Scope", "readiness", ["security"],
                [new BoundaryScopeEntry(Uuid.CreateVersion4(), "inclusion", "commitment", "Protect customer data",
                    CommitmentId, "Security", "In scope", false)]),
            "approved", new DateOnly(2026, 1, 1), Uuid.CreateVersion4(), "Approver", At), null);
}
