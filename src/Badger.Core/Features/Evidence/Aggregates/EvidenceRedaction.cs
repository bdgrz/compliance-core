using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Services;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.History;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Evidence.Commands;
using Badger.Features.Evidence.Events;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.Evidence.Aggregates;

/// <summary>Owns the current exact preparation and independent approval; complete history lives outside the command owner.</summary>
public sealed class EvidenceRedaction : Aggregate
{
    readonly Uuid _tenantId;
    DomainEvent? _selectedLegacy;
    DateTimeOffset _lastChangedAt;
    bool _emitting;

    public EvidenceRedaction(Uuid tenantId, Uuid redactionId, Uuid selectedCommandId = default)
        : base(redactionId, new EventStreamAddress(tenantId.ToString(), "evidence-redactions", redactionId.ToString()))
    {
        _tenantId = tenantId;
        // A logical id cannot cross preparation/approval kinds on this owner.
        Acceptance = new NativeAcceptance(selectedCommandId);
        On<EvidenceRedactionPrepared>(ev => ApplyPreparation(ev, ev.TenantId, ev.RedactionId, ev.ExpectedRevision, ev.Preparation));
        On<EvidenceRedactionApproved>(ev => ApplyApproval(ev, ev.TenantId, ev.RedactionId, ev.ExpectedRevision, ev.Approval));
        On<EvidenceRedactionPreparedV2>(ev => ApplyPreparation(ev, ev.TenantId, ev.RedactionId, ev.ExpectedRevision, ev.Preparation));
        On<EvidenceRedactionApprovedV2>(ev => ApplyApproval(ev, ev.TenantId, ev.RedactionId, ev.ExpectedRevision, ev.Approval));
        On<EvidenceRedactionRejected>(ApplyRejection);
    }

    public long Revision { get; private set; }
    public EvidenceRedactionPreparationFact? CurrentPreparation { get; private set; }
    public EvidenceRedactionApprovalFact? CurrentApproval { get; private set; }
    public EvidenceRedactionRejectionFact? CurrentRejection { get; private set; }
    internal DomainEvent? CurrentPreparationFact { get; private set; }
    internal NativeAcceptance Acceptance { get; }
    internal EvidenceRedactionReplayCut ReplayCut { get; } = new();
    internal bool HasSelectedLegacy => _selectedLegacy is not null;
    internal DomainEvent? SelectedLegacyFact => _selectedLegacy;
    internal DateTimeOffset LastChangedAt => _lastChangedAt;
    internal Uuid TenantId => _tenantId;

    internal Result<EvidenceRedactionPreparationFact> DecidePrepare(Uuid commandId, long expectedRevision,
        EvidenceRedactionSourceCapsule original, EvidenceRedactionSourceCapsule derived, string provenance,
        string reason, ActorReference actor, DateTimeOffset at) =>
        CurrentApproval is not null || CurrentRejection is not null
            ? Result<EvidenceRedactionPreparationFact>.Failure(TerminalReview())
            : EvidenceRedactionRules.Prepare(_tenantId, Id, Revision, CurrentPreparation, _lastChangedAt, commandId,
                expectedRevision, original, derived, provenance, reason, actor, at);

    internal Result<EvidenceRedactionApprovalFact> DecideApprove(Uuid commandId, long expectedRevision,
        Uuid preparationId, long preparedRevision, ulong derivedPosition, ActorReference actor, DateTimeOffset at,
        DateTimeOffset availableAt, EvidenceRedactionWaiverSnapshot? waiver) =>
        CurrentRejection is not null
            ? Result<EvidenceRedactionApprovalFact>.Failure(TerminalReview())
            : EvidenceRedactionRules.Approve(_tenantId, Id, Revision, CurrentPreparation, CurrentApproval, _lastChangedAt,
                commandId, expectedRevision, preparationId, preparedRevision, derivedPosition, actor, at, availableAt, waiver);

    internal Result<EvidenceRedactionRejectionFact> DecideReject(Uuid commandId, long expectedRevision,
        Uuid preparationId, long preparedRevision, ulong derivedPosition, ActorReference actor, DateTimeOffset at,
        DateTimeOffset availableAt, string comments, EvidenceRedactionWaiverSnapshot? waiver)
    {
        comments = comments?.Trim() ?? string.Empty;
        if (comments.Length is 0 or > 4000)
            return Result<EvidenceRedactionRejectionFact>.Failure(new RequestError(RequestErrorKind.Validation,
                "A rejection requires bounded review comments."));
        var decision = DecideApprove(commandId, expectedRevision, preparationId, preparedRevision, derivedPosition,
            actor, at, availableAt, waiver);
        return decision.IsSuccess
            ? Result<EvidenceRedactionRejectionFact>.Success(new(commandId, decision.Value.Revision,
                preparationId, preparedRevision, derivedPosition, availableAt, actor, at, comments, waiver))
            : Result<EvidenceRedactionRejectionFact>.Failure(decision.Error!);
    }

    internal static EvidenceRedactionApprovalFact ApprovalProof(EvidenceRedactionRejectionFact rejected) =>
        new(rejected.ReviewId, rejected.Revision, rejected.PreparationId, rejected.PreparedRevision,
            rejected.DerivedSourcePosition, rejected.DerivedAvailableAt, rejected.ReviewedBy,
            rejected.ReviewedAt, rejected.SeparationOfDutiesWaiver);

    static RequestError TerminalReview() => new(RequestErrorKind.Conflict,
        "A reviewed redaction is terminal; prepare a new redaction identity for another derivative.");

    internal Result Append(DomainEvent fact, EvidenceRedactionPreparedCut cut)
    {
        var verified = ReplayCut.Require(this);
        if (!verified.IsSuccess)
            return verified;
        if (!EvidenceRedactionRules.Fits(fact))
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "The complete native redaction event exceeds its payload bound."));
        if (cut != EvidenceRedactionPreparedCut.Of(this) || HasSelectedLegacy || Acceptance.SelectedFact is not null ||
            fact is not INativeOperationFact native || native.Operation is null ||
            native.Operation.AuthoredIntentSha256 is not { Length: 64 } ||
            !NativeKind(fact, native.Operation.CommandKind) ||
            !NativeOwnerHistory.IsOwnRoot(this, native.Operation, native.Operation.CommandKind, (ulong)Revision) ||
            native.Operation.LogicalId != Acceptance.SelectedLogicalId ||
            native.Operation.Owner != Stream || native.Operation.RootOperationId != native.Operation.LogicalId ||
            native.Operation.FirstOwner != Stream || native.Operation.AffectedOwner != Stream || native.Operation.ExpectedRevisionOwner != Stream ||
            native.Operation.Episode != RootOperation.InitialEpisode || native.FirstResponse is null || OperationResultOf(fact) is null)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "A redaction append requires its exact selected native preparation and original response cut.", true));
        _emitting = true;
        try
        {
            RaiseEvent(fact);
        }
        finally
        {
            _emitting = false;
        }
        return Result.Success;
    }

    internal static bool NativeKind(DomainEvent fact, string kind) => fact switch
    {
        EvidenceRedactionPreparedV2 => kind == nameof(PrepareEvidenceRedaction),
        EvidenceRedactionApprovedV2 => kind is nameof(ApproveEvidenceRedaction) or nameof(ReviewEvidenceRedaction),
        EvidenceRedactionRejected => kind == nameof(ReviewEvidenceRedaction),
        _ => false,
    };

    void ApplyRejection(EvidenceRedactionRejected fact)
    {
        var value = fact.Rejection;
        Observe(fact, value.ReviewId);
        (Revision, CurrentRejection, _lastChangedAt) = (value.Revision, value, value.ReviewedAt);
    }

    void ApplyPreparation(DomainEvent fact, Uuid tenantId, Uuid redactionId, long expectedRevision,
        EvidenceRedactionPreparationFact prepared)
    {
        if (tenantId != _tenantId || redactionId != Id || prepared is null)
            throw new ImmutableContentIntegrityException("The redaction preparation belongs to another owner.");
        var decided = DecidePrepare(prepared.PreparationId, expectedRevision, prepared.Original, prepared.Derived,
            prepared.Provenance, prepared.Reason, prepared.PreparedBy, prepared.PreparedAt);
        if (!decided.IsSuccess || decided.Value != prepared)
            throw new ImmutableContentIntegrityException("Redaction lineage must preserve exact immutable identities, attribution and chronology.");
        Observe(fact, prepared.PreparationId);
        (Revision, CurrentPreparation, CurrentApproval, CurrentPreparationFact, _lastChangedAt) =
            (prepared.Revision, prepared, null, fact, prepared.PreparedAt);
    }

    void ApplyApproval(DomainEvent fact, Uuid tenantId, Uuid redactionId, long expectedRevision,
        EvidenceRedactionApprovalFact approved)
    {
        if (tenantId != _tenantId || redactionId != Id || approved is null)
            throw new ImmutableContentIntegrityException("The redaction approval belongs to another owner.");
        var decided = DecideApprove(approved.ApprovalId, expectedRevision, approved.PreparationId, approved.PreparedRevision,
            approved.DerivedSourcePosition, approved.ApprovedBy, approved.ApprovedAt, approved.DerivedAvailableAt,
            approved.SeparationOfDutiesWaiver);
        if (!decided.IsSuccess || decided.Value != approved)
            throw new ImmutableContentIntegrityException("Redaction approval must preserve the exact current preparation and independent decision.");
        Observe(fact, approved.ApprovalId);
        (Revision, CurrentApproval, _lastChangedAt) = (approved.Revision, approved, approved.ApprovedAt);
    }

    void Observe(DomainEvent fact, Uuid id)
    {
        if (fact is INativeOperationFact native)
        {
            if (native.Operation is null || native.Operation.AuthoredIntentSha256 is not { Length: 64 })
                throw new ImmutableContentIntegrityException("The native redaction receipt is missing its complete operation provenance.");
            if (native.Operation.LogicalId == Acceptance.SelectedLogicalId &&
                (Acceptance.SelectedFact is not null || _selectedLegacy is not null))
                throw new ImmutableContentIntegrityException("The selected redaction receipt repeats or upgrades an occupied legacy operation.");
            Acceptance.Observe(fact);
        }
        else if (id == Acceptance.SelectedLogicalId && id != Uuid.Empty)
        {
            if (_selectedLegacy is not null)
                throw new ImmutableContentIntegrityException("The legacy redaction operation is repeated.");
            _selectedLegacy = fact;
        }
    }

    protected override void Apply(DomainEvent ev)
    {
        base.Apply(ev);
        ReplayCut.Observe(ev, _emitting);
    }

    internal static ImmutableContentRef? OperationResultOf(DomainEvent fact) => fact switch
    {
        EvidenceRedactionPreparedV2 value => value.OperationResult,
        EvidenceRedactionApprovedV2 value => value.OperationResult,
        EvidenceRedactionRejected value => value.OperationResult,
        _ => null,
    };

    internal SeparationOfDutiesWaiverScope WaiverScope(EvidenceRedactionPreparationFact prepared) =>
        EvidenceRedactionRules.WaiverScope(Id, prepared);
    internal static string IdentityDigest(EvidenceRedactionSourceCapsule source) => EvidenceRedactionRules.IdentityDigest(source);
}
