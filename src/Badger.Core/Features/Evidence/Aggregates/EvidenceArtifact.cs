using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Evidence.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Kernel.Services;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Versioning.Models;
using Badger.Features.Versioning.Rules;
using Badger.Features.Work.Models;
using Badger.Features.Evidence.Events;
using Badger.Features.Evidence.Commands;
using Badger.Features.Versioning.Services;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Evidence.Aggregates;

/// <summary>
///     Owns one evidence artifact through the M0-D16 lifecycle. Content stays unavailable until a clean inspection;
///     malware quarantines it until an attributed release, and a detected secret or invalid upload is rejected for
///     good. Each external disclosure is released here, so a later availability or classification fact stops it.
/// </summary>
public sealed class EvidenceArtifact : Aggregate
{
    readonly Uuid _tenantId;
    EvidenceArtifactRegistered? _registration;
    EvidenceArtifactInspected? _inspection;
    EvidenceArtifactQuarantineReleased? _quarantineRelease;
    long _revision;
    readonly Uuid _selectedCommandId;
    ArtifactHandlingClassChanged? _lastHandlingClassChange;
    ArtifactHandlingClassChanged? _selectedHandlingClassChange;
    string? _handlingClass;
    readonly Dictionary<Uuid, long> _disclosureReleases = [];
    long _governedRevision;

    public bool IsCreated => _registration is not null;
    public long Revision => _revision;
    public EvidenceArtifactContent? Content => _registration is null ? null :
        _registration.Content with { HandlingClass = _handlingClass ?? _registration.Content.HandlingClass };
    public string? ContentSha256 => _registration?.ContentSha256;
    public long? ContentLength => _registration?.ContentLength;
    internal EvidenceArtifactRegistered? Registration => _registration;
    public string? State { get; private set; }
    public string? StateReason { get; private set; }
    public Uuid? QuarantineReleaseRequestId => _quarantineRelease?.RequestId;
    public EvidenceArtifactQuarantineReleased? QuarantineRelease => _quarantineRelease;

    public EvidenceArtifact(Uuid tenantId, Uuid id, Uuid selectedCommandId = default)
        : base(id, EvidenceStreams.Address(tenantId, id))
    {
        _tenantId = tenantId;
        _selectedCommandId = selectedCommandId;
        On<EvidenceArtifactRegistered>(ev =>
        {
            _registration = ev;
            State = EvidenceArtifactStates.PendingInspection;
            _revision = 1;
            _governedRevision = 1;
        });
        On<EvidenceArtifactInspected>(ev =>
        {
            _inspection = ev;
            State = ev.State;
            StateReason = ev.Reason;
            _revision++;
            _governedRevision = _revision;
        });
        On<EvidenceArtifactQuarantineReleased>(ApplyQuarantineRelease);
        On<ArtifactHandlingClassChanged>(ApplyHandlingClass);
        On<EvidenceArtifactDisclosureReleased>(ApplyDisclosureRelease);
    }

    public Result<EvidenceArtifactRegistration> Register(EvidenceArtifactContent requested, string sha256,
        long length, ActorReference collector, DateTimeOffset registeredAt)
    {
        var content = EvidenceRules.Normalize(requested);
        var error = EvidenceRules.Validate(content, sha256, length);
        if (error is not null)
            return Result<EvidenceArtifactRegistration>.Failure(new RequestError(RequestErrorKind.Validation,
                error));
        if (_registration is not null)
            return _registration.Content == content && _registration.ContentSha256 == sha256 &&
                   _registration.ContentLength == length
                ? Result<EvidenceArtifactRegistration>.Success(new EvidenceArtifactRegistration(Id))
                : Result<EvidenceArtifactRegistration>.Failure(new RequestError(RequestErrorKind.Conflict,
                    "The evidence artifact already exists with different content."));
        RaiseEvent(new EvidenceArtifactRegistered(_tenantId, Id, content, sha256, length, collector,
            registeredAt));
        return Result<EvidenceArtifactRegistration>.Success(new EvidenceArtifactRegistration(Id));
    }

    /// <summary>Changes the artifact's own handling class while preserving its immutable captured content identity.</summary>
    public CommandFailure? ChangeHandlingClass(ChangeArtifactHandlingClass request, ActorReference actor, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(actor);
        var accepted = _selectedHandlingClassChange ?? (_lastHandlingClassChange?.CommandId == request.CommandId
            ? _lastHandlingClassChange : null);
        if (accepted is not null)
            return accepted.CommandId == request.CommandId && request.TenantId == _tenantId && request.ArtifactId == Id &&
                   request.ExpectedRevision == accepted.OriginalExpectedRevision &&
                   AuthoredIntentDigest.Compute(request) == accepted.AuthoredIntentSha256 &&
                   actor.Kind == "member" && Uuid.TryParse(actor.Id, out var retryActor) &&
                   Uuid.TryParse(accepted.ChangedBy.Id, out var originalActor) && retryActor == originalActor
                ? null : CommandFailure.StateConflict("The classification command accepted another intent or actor.");
        if (_registration is null)
            return CommandFailure.MissingRecord("The evidence artifact was not found.");
        if (State is EvidenceArtifactStates.Rejected or EvidenceArtifactStates.Disposed)
            return CommandFailure.StateConflict("Rejected or disposed evidence cannot change handling class.");
        if (request.ExpectedRevision != _revision)
            return CommandFailure.ForVersion(VersionedRecordRules.StaleRevision("evidence artifact", _revision));
        var rationale = request.Rationale?.Trim() ?? string.Empty;
        if (request.CommandId == Uuid.Empty || request.TenantId != _tenantId || request.ArtifactId != Id ||
            request.HandlingClass is not ("public" or "internal" or "confidential" or "restricted") ||
            rationale.Length is 0 or > EvidenceRules.MaximumTextLength || actor.Kind != "member" ||
            !Uuid.TryParse(actor.Id, out var member) || member == Uuid.Empty ||
            string.IsNullOrWhiteSpace(actor.Display) || actor.Display.Trim().Length > 200 ||
            at == default || at < _registration.RegisteredAt ||
            _lastHandlingClassChange is { } previous && at < previous.ChangedAt)
            return CommandFailure.InvalidContent("Classification requires its exact scope, a valid class, rationale and member attribution.");
        if (request.HandlingClass == Content!.HandlingClass)
            return null;
        RaiseEvent(new ArtifactHandlingClassChanged(_tenantId, Id, _revision + 1, request.CommandId,
            request.ExpectedRevision, AuthoredIntentDigest.Compute(request), Content!.HandlingClass,
            request.HandlingClass, rationale, actor with { Display = actor.Display.Trim() }, at));
        return null;
    }

    void ApplyHandlingClass(ArtifactHandlingClassChanged ev)
    {
        _handlingClass = ev.HandlingClass;
        _lastHandlingClassChange = ev;
        if (ev.CommandId == _selectedCommandId)
            _selectedHandlingClassChange = ev;
        _revision = ev.Revision;
        _governedRevision = ev.Revision;
    }

    public CommandFailure? RecordInspection(EvidenceInspectionOutcome outcome, DateTimeOffset inspectedAt)
    {
        if (!IsCreated)
            return CommandFailure.MissingRecord("The evidence artifact was not found.");
        var (state, reason) = outcome switch
        {
            EvidenceInspectionOutcome.Clean => (EvidenceArtifactStates.Available, (string?)null),
            EvidenceInspectionOutcome.Malware => (EvidenceArtifactStates.Quarantined, EvidenceArtifactStates.Malware),
            EvidenceInspectionOutcome.SecretDetected =>
                (EvidenceArtifactStates.Rejected, EvidenceArtifactStates.SecretDetected),
            EvidenceInspectionOutcome.Invalid => (EvidenceArtifactStates.Rejected, EvidenceArtifactStates.Invalid),
            _ => (null, null),
        };
        if (state is null)
            return CommandFailure.InvalidContent("The inspection outcome is not recognized.");
        // The same outcome at the same instant is an exact retry of the committed inspection, even after later
        // facts such as a quarantine release.
        if (_inspection is { } inspected)
            return inspected.State == state && inspected.Reason == reason && inspected.InspectedAt == inspectedAt
                ? null
                : CommandFailure.StateConflict("The evidence artifact has already been inspected.");
        if (inspectedAt == default || _registration is null || inspectedAt < _registration.RegisteredAt)
            return CommandFailure.InvalidContent("An inspection cannot precede the artifact registration.");
        RaiseEvent(new EvidenceArtifactInspected(_tenantId, Id, state, reason, inspectedAt));
        return null;
    }

    /// <summary>
    ///     Releases this artifact to one requested disclosure, or refuses it. The disclosure pins the revision its
    ///     approver saw: any later availability or classification fact refuses it. Releases to other disclosures do
    ///     not. A refusal needs no fact because a pinned revision can never become current again.
    /// </summary>
    public ArtifactDisclosureRelease ReleaseForDisclosure(Uuid disclosureId, long artifactRevision,
        DateTimeOffset releasedAt)
    {
        if (_disclosureReleases.TryGetValue(disclosureId, out var accepted))
            return accepted == artifactRevision
                ? ArtifactDisclosureRelease.Accepted
                : ArtifactDisclosureRelease.Refused("The artifact was released to this disclosure at another revision.");
        if (!IsCreated || Content is not { } content)
            return ArtifactDisclosureRelease.Refused("The evidence artifact was not found.");
        if (State != EvidenceArtifactStates.Available)
            return ArtifactDisclosureRelease.Refused("Only available, inspected evidence can be disclosed.");
        if (artifactRevision < _governedRevision || artifactRevision > _revision)
            return ArtifactDisclosureRelease.Refused(
                "The artifact's availability or classification changed after the disclosure was approved.");
        RaiseEvent(new EvidenceArtifactDisclosureReleased(_tenantId, Id, _revision + 1, disclosureId,
            artifactRevision, content.HandlingClass, releasedAt));
        return ArtifactDisclosureRelease.Accepted;
    }

    void ApplyDisclosureRelease(EvidenceArtifactDisclosureReleased ev)
    {
        _disclosureReleases[ev.DisclosureId] = ev.ArtifactRevision;
        _revision = ev.Revision;
    }

    // Only a malware quarantine can be released; a detected secret or invalid upload never becomes available.
    public CommandFailure? ReleaseQuarantine(long expectedRevision, Uuid requestId,
        DateTimeOffset rescannedAt, string rationale, ActorReference decidedBy,
        DateTimeOffset decidedAt)
    {
        if (!IsCreated)
            return CommandFailure.MissingRecord("The evidence artifact was not found.");
        if (_quarantineRelease is { } prior)
            return IsSameRelease(prior, expectedRevision, rationale, decidedBy)
                ? null
                : CommandFailure.StateConflict("The quarantine release decision is immutable.");
        if (State != EvidenceArtifactStates.Quarantined || _inspection is null)
            return CommandFailure.StateConflict("Only a quarantined evidence artifact can be released.");
        if (expectedRevision != _revision)
            return CommandFailure.ForVersion(VersionedRecordRules.StaleRevision("evidence artifact",
                _revision));
        rationale = rationale?.Trim() ?? string.Empty;
        if (requestId == Uuid.Empty || string.IsNullOrWhiteSpace(rationale) ||
            rationale.Length > EvidenceRules.MaximumTextLength || decidedBy is not
            { Kind: "member", Id.Length: > 0, Display.Length: > 0 and <= 200 } ||
            !Uuid.TryParse(decidedBy.Id, out var memberId) || memberId == Uuid.Empty ||
            rescannedAt == default || decidedAt == default || rescannedAt > decidedAt ||
            rescannedAt < _inspection.InspectedAt)
            return CommandFailure.InvalidContent(
                "A quarantine release requires a member decision, a clean rescan after the inspection and a bounded rationale.");
        RaiseEvent(new EvidenceArtifactQuarantineReleased(_tenantId, Id, _revision + 1,
            requestId, "clean", rescannedAt, rationale, decidedBy, decidedAt));
        return null;
    }

    // One artifact has one release, so its revision, rationale and member identify a retry. The request id, the
    // rescan time and the member's display name differ on every attempt and say nothing about intent.
    internal static bool IsSameRelease(EvidenceArtifactQuarantineReleased prior, long expectedRevision,
        string? rationale, ActorReference? decidedBy) => prior.Revision == expectedRevision + 1 &&
        prior.Rationale == rationale?.Trim() && prior.DecidedBy.Kind == decidedBy?.Kind &&
        prior.DecidedBy.Id == decidedBy?.Id;

    void ApplyQuarantineRelease(EvidenceArtifactQuarantineReleased ev)
    {
        _quarantineRelease = ev;
        State = EvidenceArtifactStates.Available;
        StateReason = null;
        _revision = ev.Revision;
        _governedRevision = ev.Revision;
    }
}
