using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Snapshots.Events;
using Badger.Features.Snapshots.Models;
namespace Badger.Features.Snapshots.Aggregates;

public sealed class ImmutableSnapshot : Aggregate
{
    readonly Uuid _tenantId;
    bool _isFrozen;
    Uuid _rootSnapshotId;
    Uuid? _amendsSnapshotId;
    Uuid _programId;
    string? _kind;
    ProgramScopeManifest? _manifest;
    string? _contentSha256;
    string? _canonicalManifest;
    string? _amendmentReason;
    Uuid _eventTenantId;
    Uuid _eventSnapshotId;
    Uuid _actorMemberId;
    string? _actorDisplay;
    DateTimeOffset _frozenAt;

    public bool IsFrozen => _isFrozen;
    public Uuid RootSnapshotId => _rootSnapshotId;
    public Uuid? AmendsSnapshotId => _amendsSnapshotId;
    public Uuid ProgramId => _programId;
    public string? Kind => _kind;
    public ProgramScopeManifest? Manifest => _manifest;
    public string? CanonicalManifest => _canonicalManifest;
    public string? ContentSha256 => _contentSha256;
    public string? AmendmentReason => _amendmentReason;
    public Uuid EventTenantId => _eventTenantId;
    public Uuid EventSnapshotId => _eventSnapshotId;
    public Uuid ActorMemberId => _actorMemberId;
    public string? ActorDisplay => _actorDisplay;
    public DateTimeOffset FrozenAt => _frozenAt;

    public ImmutableSnapshot(Uuid tenantId, Uuid snapshotId)
        : base(snapshotId, new EventStreamAddress(tenantId.ToString(), "snapshots",
            snapshotId.ToString()))
    {
        _tenantId = tenantId;
        On<SnapshotFrozen>(ev =>
        {
            _isFrozen = true;
            _rootSnapshotId = ev.RootSnapshotId;
            _amendsSnapshotId = ev.AmendsSnapshotId;
            _programId = ev.ProgramId;
            _kind = ev.Kind;
            _manifest = ev.Manifest;
            _contentSha256 = ev.ContentSha256;
            _canonicalManifest = ev.CanonicalManifest;
            _amendmentReason = ev.AmendmentReason;
            _eventTenantId = ev.TenantId;
            _eventSnapshotId = ev.SnapshotId;
            _actorMemberId = ev.ActorMemberId;
            _actorDisplay = ev.ActorDisplay;
            _frozenAt = ev.FrozenAt;
        });
    }

    public Result<SnapshotRegistration> Freeze(Uuid rootSnapshotId, Uuid? amendsSnapshotId,
        Uuid programId, ProgramScopeManifest manifest, string canonicalManifest,
        string contentSha256, string? amendmentReason, Uuid actorMemberId,
        string actorDisplay, DateTimeOffset frozenAt)
    {
        amendmentReason = amendmentReason?.Trim();
        if (_tenantId == Uuid.Empty || rootSnapshotId == Uuid.Empty || programId == Uuid.Empty ||
            actorMemberId == Uuid.Empty || string.IsNullOrWhiteSpace(canonicalManifest) ||
            string.IsNullOrWhiteSpace(contentSha256) ||
            amendsSnapshotId == Uuid.Empty ||
            (amendsSnapshotId is null) != (amendmentReason is null) ||
            (amendmentReason is not null && string.IsNullOrWhiteSpace(amendmentReason)) ||
            (amendsSnapshotId is null && rootSnapshotId != Id) ||
            (amendsSnapshotId is not null &&
             (amendsSnapshotId == Id || rootSnapshotId == Id)) ||
            manifest.TenantId != _tenantId || manifest.ProgramId != programId || manifest.ProgramRevision < 1 ||
            manifest.BoundaryId == Uuid.Empty || manifest.ApprovedBoundaryVersionId == Uuid.Empty ||
            !IsLowercaseSha256(manifest.ProgramContentSha256) || !IsLowercaseSha256(manifest.BoundaryContentSha256) ||
            !SnapshotContentIdentity.MatchesManifest(manifest, canonicalManifest, contentSha256))
            return Result<SnapshotRegistration>.Failure(new RequestError(RequestErrorKind.Validation,
                "The snapshot requires a complete source manifest and amendment linkage."));
        if (_isFrozen)
            return _rootSnapshotId == rootSnapshotId &&
                   _amendsSnapshotId == amendsSnapshotId &&
                   _programId == programId &&
                   _kind == "program_scope" &&
                   _manifest == manifest &&
                   _contentSha256 == contentSha256 &&
                   _canonicalManifest == canonicalManifest &&
                   _amendmentReason == amendmentReason &&
                   _actorMemberId == actorMemberId
                ? Result<SnapshotRegistration>.Success(new SnapshotRegistration(Id,
                    _contentSha256!))
                : Result<SnapshotRegistration>.Failure(new RequestError(RequestErrorKind.Conflict,
                    "The snapshot already exists with different content."));
        RaiseEvent(new SnapshotFrozen(_tenantId, Id, rootSnapshotId, amendsSnapshotId,
            programId, "program_scope", manifest, canonicalManifest, contentSha256,
            amendmentReason?.Trim(), actorMemberId, actorDisplay, frozenAt));
        return Result<SnapshotRegistration>.Success(new SnapshotRegistration(Id, contentSha256));
    }

    /// <summary>
    ///     Answers a repeated freeze from the recorded fact alone. The sources it named may have moved or become
    ///     invisible since, which cannot undo a snapshot that already exists.
    /// </summary>
    public Result<SnapshotRegistration> Repeat(Uuid programId, long programRevision, Uuid boundaryId,
        Uuid approvedBoundaryVersionId, Uuid? amendsSnapshotId, string? amendmentReason, Uuid actorMemberId) =>
        _manifest is { } manifest && _programId == programId && manifest.ProgramRevision == programRevision &&
        manifest.BoundaryId == boundaryId && manifest.ApprovedBoundaryVersionId == approvedBoundaryVersionId &&
        _amendsSnapshotId == amendsSnapshotId && _amendmentReason == amendmentReason?.Trim() &&
        _actorMemberId == actorMemberId
            ? Result<SnapshotRegistration>.Success(new SnapshotRegistration(Id, _contentSha256!))
            : Result<SnapshotRegistration>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The snapshot already exists with different content."));

    static bool IsLowercaseSha256(string? value) => value is { Length: 64 } &&
        value.All(character => character is >= '0' and <= '9' or >= 'a' and <= 'f');
}
