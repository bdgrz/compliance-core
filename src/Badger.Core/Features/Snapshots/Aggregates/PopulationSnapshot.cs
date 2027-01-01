using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Snapshots.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.Snapshots.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Snapshots.Events;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Snapshots.Aggregates;

/// <summary>
///     The reusable immutable population snapshot (EN-03). A snapshot is frozen once with
///     canonical rows and their content identity; corrections are new, attributable amendment
///     snapshots that link to the original and its lineage root without changing either.
///     A population that fits one storage chunk is frozen inline. A larger population is frozen
///     as a manifest over <see cref="PopulationSnapshotChunk" /> streams, which
///     <see cref="PopulationSnapshotContent" /> reads and verifies.
/// </summary>
public sealed class PopulationSnapshot : Aggregate
{
    /// <summary>The most rows an inline freeze may retain in its single frozen event.</summary>
    internal const int MaximumInlineRows = 500;

    readonly Uuid _tenantId;
    PopulationSnapshotFrozen? _frozen;

    public PopulationSnapshot(Uuid tenantId, Uuid snapshotId)
        : base(snapshotId, new EventStreamAddress(tenantId.ToString(), "population-snapshots",
            snapshotId.ToString()))
    {
        _tenantId = tenantId;
        On<PopulationSnapshotFrozen>(ev => _frozen = ev);
    }

    public bool IsFrozen => _frozen is not null;

    /// <summary>The freeze fact, once recorded; a launch pins it as the proof of the snapshot its items came from.</summary>
    public PopulationSnapshotFrozen? FrozenFact => _frozen;
    public Uuid RootSnapshotId => _frozen?.RootSnapshotId ?? Uuid.Empty;
    public Uuid? AmendsSnapshotId => _frozen?.AmendsSnapshotId;
    public string? Kind => _frozen?.Kind;
    public long RowCount => _frozen?.RowCount ?? 0;
    public int ChunkCount => _frozen?.ChunkCount ?? 0;
    public string? ContentSha256 => _frozen?.ContentSha256;
    public string? AmendmentReason => _frozen?.AmendmentReason;
    public ActorReference? FrozenBy => _frozen?.FrozenBy;
    public DateTimeOffset FrozenAt => _frozen?.FrozenAt ?? default;

    /// <summary>The inline rows; empty when the rows are held in storage chunks.</summary>
    public IReadOnlyList<PopulationRow> Rows => _frozen?.Rows ?? [];

    /// <summary>The number of storage chunks, or zero for an inline snapshot.</summary>
    public int StoredChunkCount => _frozen?.StoredChunkCount ?? 0;
    public string? StorageManifestSha256 => _frozen?.StorageManifestSha256;

    /// <summary>True when the retained event belongs to this tenant stream.</summary>
    public bool HasIntactIdentity =>
        _frozen is { } frozen && frozen.TenantId == _tenantId && frozen.SnapshotId == Id;

    /// <summary>
    ///     True for an inline snapshot whose retained rows still hash to its identity. A chunked
    ///     snapshot is verified with its chunks by <see cref="PopulationSnapshotContent" />.
    /// </summary>
    public bool HasIntactContent =>
        _frozen is { StoredChunkCount: 0 } frozen && HasIntactIdentity &&
        PopulationContentIdentity.Compute(frozen.Kind, frozen.Rows) is { IsSuccess: true } digest &&
        digest.Value.Sha256 == frozen.ContentSha256 && digest.Value.RowCount == frozen.RowCount;

    /// <summary>Freezes a population small enough for one event inline.</summary>
    public Result<SnapshotRegistration> Freeze(Uuid rootSnapshotId, Uuid? amendsSnapshotId,
        string kind, IReadOnlyList<PopulationRow> rows, string contentSha256,
        string? amendmentReason, ActorReference frozenBy, DateTimeOffset frozenAt)
    {
        amendmentReason = amendmentReason?.Trim();
        if (rows is null || rows.Count > MaximumInlineRows ||
            !HasValidLinkage(rootSnapshotId, amendsSnapshotId, amendmentReason, frozenBy))
            return Failure(RequestErrorKind.Validation,
                "The snapshot requires bounded rows and valid amendment linkage.");
        var digest = PopulationContentIdentity.Compute(kind, rows);
        if (!digest.IsSuccess)
            return Result<SnapshotRegistration>.Failure(digest.Error);
        if (!string.Equals(digest.Value.Sha256, contentSha256, StringComparison.Ordinal))
            return Failure(RequestErrorKind.Validation,
                "The snapshot content identity does not match its rows.");
        var plan = PopulationSnapshotStorage.Plan(kind, rows);
        if (!plan.IsSuccess)
            return Result<SnapshotRegistration>.Failure(plan.Error);
        if (plan.Value.Count > 1)
            return Failure(RequestErrorKind.Validation,
                "The population exceeds one storage chunk and must be frozen in chunks.");
        if (_frozen is not null)
            return Replay(rootSnapshotId, amendsSnapshotId, kind, contentSha256, amendmentReason,
                frozenBy, null);
        RaiseEvent(new PopulationSnapshotFrozen(_tenantId, Id, rootSnapshotId, amendsSnapshotId,
            kind, [.. rows], digest.Value.RowCount, digest.Value.ChunkCount, contentSha256,
            amendmentReason, frozenBy, frozenAt));
        return Result<SnapshotRegistration>.Success(new SnapshotRegistration(Id, contentSha256));
    }

    /// <summary>
    ///     Freezes the manifest of a population whose rows were already stored, in order, as the
    ///     planned chunks. The manifest commit is what makes the snapshot visible.
    /// </summary>
    public Result<SnapshotRegistration> FreezeChunked(Uuid rootSnapshotId, Uuid? amendsSnapshotId,
        string kind, PopulationDigest digest, IReadOnlyList<PopulationStorageChunk> chunks,
        string? amendmentReason, ActorReference frozenBy, DateTimeOffset frozenAt)
    {
        amendmentReason = amendmentReason?.Trim();
        if (digest is null || chunks is null || chunks.Count is < 2 or > PopulationSnapshotStorage.MaximumChunks ||
            chunks.Any(chunk => chunk is null) ||
            chunks.Sum(chunk => (long)chunk.Count) != digest.RowCount ||
            !HasValidLinkage(rootSnapshotId, amendsSnapshotId, amendmentReason, frozenBy))
            return Failure(RequestErrorKind.Validation,
                "The snapshot requires ordered storage chunks and valid amendment linkage.");
        if (!PopulationContentIdentity.Compute(kind, []).IsSuccess || !IsSha256(digest.Sha256) ||
            digest.ChunkCount != (digest.RowCount + PopulationContentIdentity.RowsPerChunk - 1) /
            PopulationContentIdentity.RowsPerChunk)
            return Failure(RequestErrorKind.Validation,
                "The snapshot requires a valid kind and population identity.");
        var start = 0;
        for (var index = 0; index < chunks.Count; index++)
        {
            var chunk = chunks[index];
            if (chunk.Index != index || chunk.Start != start)
                return Failure(RequestErrorKind.Validation,
                    "The snapshot storage chunks must be ordered.");
            if (chunk.Count is < 1 or > PopulationSnapshotStorage.MaximumRowsPerChunk ||
                chunk.EncodedBytes is < 1 or > PopulationSnapshotStorage.ChunkByteBudget ||
                !IsSha256(chunk.Sha256))
                return Failure(RequestErrorKind.Validation,
                    "The snapshot storage chunks must be bounded and carry a valid digest.");
            start += chunk.Count;
        }
        var manifest = PopulationSnapshotStorage.ManifestSha256(kind, digest.RowCount, chunks);
        if (_frozen is not null)
            return Replay(rootSnapshotId, amendsSnapshotId, kind, digest.Sha256, amendmentReason,
                frozenBy, manifest);
        RaiseEvent(new PopulationSnapshotFrozen(_tenantId, Id, rootSnapshotId, amendsSnapshotId,
            kind, [], digest.RowCount, digest.ChunkCount, digest.Sha256, amendmentReason, frozenBy,
            frozenAt, chunks.Count, manifest));
        return Result<SnapshotRegistration>.Success(new SnapshotRegistration(Id, digest.Sha256));
    }

    static bool IsSha256(string? value) =>
        value is { Length: 64 } && value.All(character => character is (>= '0' and <= '9') or (>= 'a' and <= 'f'));

    bool HasValidLinkage(Uuid rootSnapshotId, Uuid? amendsSnapshotId, string? amendmentReason,
        ActorReference frozenBy) =>
        frozenBy is not null && rootSnapshotId != Uuid.Empty &&
        (amendsSnapshotId is null) == (amendmentReason is null) &&
        amendmentReason is not { Length: 0 or > 4000 } &&
        (amendsSnapshotId is not null || rootSnapshotId == Id) &&
        (amendsSnapshotId is null || (amendsSnapshotId != Id && rootSnapshotId != Id));

    Result<SnapshotRegistration> Replay(Uuid rootSnapshotId, Uuid? amendsSnapshotId, string kind,
        string contentSha256, string? amendmentReason, ActorReference frozenBy,
        string? storageManifestSha256)
    {
        var frozen = _frozen!;
        return frozen.RootSnapshotId == rootSnapshotId &&
               frozen.AmendsSnapshotId == amendsSnapshotId && frozen.Kind == kind &&
               frozen.ContentSha256 == contentSha256 &&
               frozen.AmendmentReason == amendmentReason &&
               frozen.FrozenBy.Id == frozenBy.Id &&
               frozen.StorageManifestSha256 == storageManifestSha256
            ? Result<SnapshotRegistration>.Success(new SnapshotRegistration(Id, contentSha256))
            : Failure(RequestErrorKind.Conflict,
                "The snapshot already exists with different content.");
    }

    static Result<SnapshotRegistration> Failure(RequestErrorKind kind, string message) =>
        Result<SnapshotRegistration>.Failure(new RequestError(kind, message));
}
