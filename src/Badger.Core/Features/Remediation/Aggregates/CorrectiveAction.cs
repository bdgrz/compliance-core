using Cntryl.Portia;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Contracts;
using Badger.Features.SourceUse.Models;
using Badger.Features.SourceUse.Services;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Versioning.Models;
using Badger.Features.Versioning.Rules;
using Badger.Features.Versioning.Services;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Remediation.Events;
namespace Badger.Features.Remediation.Aggregates;

/// <summary>
///     One corrective action of a finding, identified by its finding and action. It is materialized from the
///     finding's admission at revision one, changed while open, then completed or cancelled, and held by finding closures through
///     <see cref="SourceUseReservations" />: an active use does not advance the public revision but blocks completion
///     until it is settled, and a settlement for a closed parent installs the closed-generation fence that releasing
///     the temporary use never removes. The logical revision counts content facts of this action only.
/// </summary>
public sealed class CorrectiveAction : Aggregate, ISourceUseOwner
{
    /// <summary>Stream area of every corrective action (the realm is the tenant).</summary>
    public const string Area = "corrective-actions";

    /// <summary>The identity owner type of a corrective action.</summary>
    public const string OwnerType = "CorrectiveAction";

    readonly Uuid _tenantId;
    readonly Uuid _programId;
    readonly Uuid _findingId;
    readonly Uuid _actionId;
    long? _closedByGeneration;
    CorrectiveActionAddedV2? _added;
    CorrectiveActionCompletedV2? _completed;
    CorrectiveActionCancelled? _cancelled;
    CorrectiveActionChanged? _changed;
    long _revision;

    /// <summary>Opens one action, selecting the logical operation to resolve.</summary>
    public CorrectiveAction(Uuid tenantId, Uuid programId, Uuid findingId, Uuid actionId, Uuid selectedLogicalId = default)
        : base(IdentityOf(tenantId, programId, findingId, actionId),
            new EventStreamAddress(tenantId.ToString(), Area, IdentityOf(tenantId, programId, findingId, actionId).ToString()))
    {
        (_tenantId, _programId, _findingId, _actionId) = (tenantId, programId, findingId, actionId);
        Acceptance = new NativeAcceptance(selectedLogicalId);
        Uses = new SourceUseReservations(Stream);
        On<CorrectiveActionAddedV2>(Apply);
        On<CorrectiveActionCompletedV2>(Apply);
        On<CorrectiveActionCancelled>(Apply);
        On<CorrectiveActionChanged>(Apply);
        On<CorrectiveActionFindingClosureUseAuthorized>(granted =>
        {
            Acceptance.Observe(granted);

            Uses.ApplyGranted(SourceUsePurpose.FindingClosure, granted);
        });
        On<CorrectiveActionFindingClosureUseSettled>(settled =>
        {
            Acceptance.Observe(settled);
            Uses.ApplySettled(SourceUsePurpose.FindingClosure, settled);
            if (settled.Disposition == SourceUseSettlementDisposition.ParentClosed)
                _closedByGeneration ??= settled.Generation;

        });
    }

    /// <summary>The identity of the action of a finding.</summary>
    public static Uuid IdentityOf(Uuid tenantId, Uuid programId, Uuid findingId, Uuid actionId) =>
        AggregateIdentity.Create(OwnerType, tenantId, programId, findingId, actionId);

    /// <inheritdoc />
    public SourceUseReservations Uses { get; }

    /// <inheritdoc />
    public NativeAcceptance Acceptance { get; }

    /// <summary>The action identity.</summary>
    public Uuid ActionId => _actionId;

    /// <summary>The finding this action belongs to.</summary>
    public Uuid FindingId => _findingId;

    /// <summary>The logical revision: one at materialization, then advanced by each edit and terminal resolution.</summary>
    public long Revision => _revision;

    /// <summary>True once the action was materialized.</summary>
    public bool IsMaterialized => _added is not null;

    /// <summary>True once the action was completed.</summary>
    public bool IsCompleted => _completed is not null;

    /// <summary>True once the action was cancelled.</summary>
    public bool IsCancelled => Cancelled is not null;

    /// <summary>The cancellation fact, once recorded.</summary>
    public CorrectiveActionCancelled? Cancelled => _cancelled;

    /// <summary>The latest change of the action's editable terms.</summary>
    public CorrectiveActionChanged? Changed => _changed;

    /// <summary>The terminal completion or cancellation, once the action is resolved.</summary>
    public DomainEvent? Resolution => (DomainEvent?)_completed ?? _cancelled;

    /// <summary>The materialization fact, once recorded.</summary>
    public CorrectiveActionAddedV2? Added => _added;

    /// <summary>The completion fact, once recorded.</summary>
    public CorrectiveActionCompletedV2? Completed => _completed;

    /// <summary>The latest content fact: the terminal resolution, or the materialization while open.</summary>
    public DomainEvent? Latest => Resolution ?? (DomainEvent?)_changed ?? _added;

    /// <summary>The first parent generation whose verified closed settlement permanently fenced this action.</summary>
    public long? ClosedByGeneration => _closedByGeneration;

    /// <summary>The original lifecycle content fact; technical use history is resolved by its verified selection.</summary>
    public DomainEvent? ContentFactById(Uuid eventId) => _added?.Metadata.EventId == eventId ? _added
        : _completed?.Metadata.EventId == eventId ? _completed
        : _cancelled?.Metadata.EventId == eventId ? _cancelled
        : _changed?.Metadata.EventId == eventId ? _changed : null;

    /// <summary>Checks that the action can be materialized.</summary>
    public Result PrepareMaterialize() => _added is null
        ? Result.Success
        : Result.Failure(new RequestError(RequestErrorKind.Conflict, "The corrective action is already materialized."));

    /// <summary>Materializes the admitted action as a receiver fact at revision one.</summary>
    public Result Materialize(OperationProvenance operation, ImmutableContentRef actionContent, ImmutableContentRef intent)
    {
        ArgumentNullException.ThrowIfNull(operation);
        var prepared = PrepareMaterialize();
        if (!prepared.IsSuccess)
            return prepared;
        if (operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A materialization is recorded on the action's own stream."));
        RaiseEvent(new CorrectiveActionAddedV2(operation.LogicalId, _tenantId, _programId, _findingId, 1,
            actionContent, operation, intent, null, null));
        return Result.Success;
    }

    /// <summary>Checks that the action can be completed at the expected revision.</summary>
    public Result PrepareComplete(long expectedRevision)
    {
        if (_added is null)
            return Fail(CommandFailure.MissingRecord("The corrective action was not found."));
        if (_closedByGeneration is not null)
            return Fail(CommandFailure.StateConflict(
                "The corrective action is fenced by a closed finding generation."));
        if (Uses.HasActiveUse)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "A finding closure holds this corrective action; retry when it settles.", true));
        if (expectedRevision != _revision)
            return Fail(CommandFailure.ForVersion(VersionedRecordRules.StaleRevision("corrective action", _revision)));
        return Resolution is not null
            ? Fail(CommandFailure.StateConflict(_completed is not null
                ? "The corrective action is already completed." : "The corrective action is already cancelled."))
            : Result.Success;
    }

    /// <summary>Records the completion as the root native fact of its operation.</summary>
    public Result Complete(OperationProvenance operation, string resolutionNotes, ImmutableContentRef evidenceManifest,
        Uuid completedByMemberId, AccessControl.Models.ActorReference completedBy, DateTimeOffset completedAt,
        ImmutableContentRef firstResponse, ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (operation.Owner != Stream || operation.OriginalExpectedRevision is not { } expected)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A completion is a root operation of its own action with an expected revision."));
        var prepared = PrepareComplete((long)expected);
        if (!prepared.IsSuccess)
            return prepared;
        RaiseEvent(new CorrectiveActionCompletedV2(operation.LogicalId, _tenantId, _programId, _findingId,
            _revision + 1, _actionId, resolutionNotes, evidenceManifest, completedByMemberId, completedBy,
            completedAt, operation, firstResponse, operationResult));
        return Result.Success;
    }

    /// <summary>Cancels an open action with a reason on its own owner.</summary>
    public Result Cancel(OperationProvenance operation, string reason, Uuid cancelledByMemberId,
        ActorReference cancelledBy, DateTimeOffset cancelledAt, ImmutableContentRef firstResponse,
        ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (operation.Owner != Stream || operation.OriginalExpectedRevision is not { } expected)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A cancellation is a root operation of its own action with an expected revision."));
        var prepared = PrepareComplete((long)expected);
        if (!prepared.IsSuccess)
            return prepared;
        if (!ValidCancellation(reason, cancelledByMemberId, cancelledBy, cancelledAt))
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "Cancelling a corrective action requires a reason of at most 4000 characters and an attributable member."));
        RaiseEvent(new CorrectiveActionCancelled(operation.LogicalId, _tenantId, _programId, _findingId,
            _revision + 1, _actionId, reason.Trim(), cancelledByMemberId, cancelledBy, cancelledAt,
            operation, firstResponse, operationResult));
        return Result.Success;
    }

    /// <summary>Changes the editable terms of an open action on its own owner.</summary>
    public Result Change(OperationProvenance operation, string description, Uuid ownerMemberId, DateOnly dueOn,
        ActorReference changedBy, DateTimeOffset changedAt, ImmutableContentRef firstResponse,
        ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (operation.Owner != Stream || operation.OriginalExpectedRevision is not { } expected)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A change is a root operation of its own action with an expected revision."));
        var prepared = PrepareComplete((long)expected);
        if (!prepared.IsSuccess)
            return prepared;
        if (!ValidChange(description, ownerMemberId, dueOn, changedBy, changedAt) ||
            operation.Actor != changedBy || operation.AcceptedAt != changedAt)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "Changing corrective work requires a description, owner, due date and attributable member."));
        RaiseEvent(new CorrectiveActionChanged(operation.LogicalId, _tenantId, _programId, _findingId,
            _revision + 1, _actionId, description.Trim(), ownerMemberId, dueOn, changedBy, changedAt,
            operation, firstResponse, operationResult));
        return Result.Success;
    }

    /// <summary>Holds this exact completed action for a finding closure; the revision does not advance.</summary>
    public Result AuthorizeFindingClosureUse(OperationProvenance operation, ImmutableContentRef intent, long generation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(intent);
        if (_added is null || operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "Only a materialized action can be held, on its own stream.", true));
        Uses.RequireForAppend(SourceUsePurpose.FindingClosure, operation, generation, Version, CommittedStreamPosition);
        RaiseEvent(new CorrectiveActionFindingClosureUseAuthorized(Stream, _revision, generation, intent, null,
            operation, null, null));
        return Result.Success;
    }

    /// <summary>Settles a closure use, or fences its key when no grant exists yet.</summary>
    public Result SettleFindingClosureUse(OperationProvenance operation, ImmutableContentRef intent, long generation,
        SourceUseSettlementDisposition disposition)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(intent);
        if (operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A settlement is recorded on the action's own stream."));
        Uses.RequireForAppend(SourceUsePurpose.FindingClosure, operation, generation, Version, CommittedStreamPosition);
        RaiseEvent(new CorrectiveActionFindingClosureUseSettled(Stream, _revision, generation, intent, null,
            operation, null, null, disposition));
        return Result.Success;
    }

    void Apply(CorrectiveActionAddedV2 ev)
    {
        Acceptance.Observe(ev);

        _added = ev;
        _revision = 1;
    }

    void Apply(CorrectiveActionCompletedV2 ev)
    {
        Acceptance.Observe(ev);

        _completed = ev;
        _revision = ev.Revision;
    }

    void Apply(CorrectiveActionCancelled ev)
    {
        Acceptance.Observe(ev);

        _cancelled = ev;
        _revision = ev.Revision;
    }

    static bool ValidCancellation(string? reason, Uuid memberId, ActorReference? actor, DateTimeOffset at) =>
        FindingRules.IsBoundedText(reason, FindingRules.MaximumTextLength) && memberId != Uuid.Empty &&
        actor is { Kind: "member" } && Uuid.TryParse(actor.Id, null, out var actorId) && actorId == memberId &&
        at != default;

    void Apply(CorrectiveActionChanged ev)
    {
        Acceptance.Observe(ev);

        _changed = ev;
        _revision = ev.Revision;
    }

    bool ValidChange(string? description, Uuid ownerMemberId, DateOnly dueOn, ActorReference? actor, DateTimeOffset at) =>
        FindingRules.ValidateAction(_actionId, description, ownerMemberId, dueOn) is null &&
        actor is { Kind: "member" } && Uuid.TryParse(actor.Id, null, out var memberId) && memberId != Uuid.Empty &&
        at != default;

    static Result Fail(CommandFailure failure) => Result.Failure(failure.ToRequestError());
    protected override void Apply(DomainEvent ev)
    {
        base.Apply(ev);
        Uses.ObserveOwnerFact(ev);
    }
}
