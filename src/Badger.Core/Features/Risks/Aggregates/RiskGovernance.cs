using Cntryl.Portia;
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
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Versioning.Models;
using Badger.Features.Versioning.Rules;
using Badger.Features.Versioning.Services;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Events;
using Badger.Features.SourceUse.Contracts;
using Badger.Features.SourceUse.Models;
using Badger.Features.SourceUse.Services;
namespace Badger.Features.Risks.Aggregates;

/// <summary>
///     One risk's owner and reassessment obligations. The logical revision counts the owner assignments and the
///     reassessment triggers of this risk only, so risks, control treatment lines and actions are independent owners
///     and no program-wide ledger revision or cap exists. Semantic trigger deduplication is verified outside this bounded
///     owner at an exact history cut, then fenced through append.
/// </summary>
public sealed class RiskGovernance : Aggregate, ISourceUseOwner
{
    /// <summary>Stream area of every risk governance owner (the realm is the tenant).</summary>
    public const string Area = "risk-governance";

    /// <summary>The identity owner type of a risk's governance.</summary>
    public const string OwnerType = "RiskGovernance";

    readonly Uuid _tenantId;
    readonly Uuid _programId;
    readonly Uuid _riskId;
    RiskOwnerAssigned? _owner;
    DomainEvent? _latest;
    long _revision;

    /// <summary>Opens one risk's governance, selecting the logical operation to resolve.</summary>
    public RiskGovernance(Uuid tenantId, Uuid programId, Uuid riskId, Uuid selectedLogicalId = default)
        : base(IdentityOf(tenantId, programId, riskId),
            new EventStreamAddress(tenantId.ToString(), Area, IdentityOf(tenantId, programId, riskId).ToString()))
    {
        (_tenantId, _programId, _riskId) = (tenantId, programId, riskId);
        Acceptance = new NativeAcceptance(selectedLogicalId);
        Uses = new SourceUseReservations(Stream);
        On<RiskOwnerAssigned>(Apply);
        On<RiskReassessmentTriggered>(Apply);
        On<RiskGovernanceDecisionUseAuthorized>(granted =>
        {
            Acceptance.Observe(granted);
            Uses.ApplyGranted(SourceUsePurpose.RiskDecision, granted);
        });
        On<RiskGovernanceDecisionUseSettled>(settled =>
        {
            Acceptance.Observe(settled);
            Uses.ApplySettled(SourceUsePurpose.RiskDecision, settled);
        });
    }

    /// <summary>The identity of the governance of a risk.</summary>
    public static Uuid IdentityOf(Uuid tenantId, Uuid programId, Uuid riskId) =>
        AggregateIdentity.Create(OwnerType, tenantId, programId, riskId);

    /// <summary>The deterministic stable identity of a reassessment trigger, so a replayed reaction never raises it twice.</summary>
    public static Uuid TriggerIdFor(Uuid programId, Uuid riskId, string triggerKind, string sourceReference) =>
        Uuid.CreateVersion5(Uuid.CreateVersion5(programId, "risk-reassessment-trigger"),
            riskId + "|" + triggerKind + "|" + sourceReference);

    /// <summary>The historical deterministic content convention, retained for source/test identity; new writes may use fresh verified blob ids.</summary>
    public static Uuid TriggerContentId(Uuid triggerId) => Uuid.CreateVersion5(triggerId, RiskContent.TriggerSchema);

    /// <summary>The risk decisions that hold this owner; while one does, no owner is assigned and no trigger is raised.</summary>
    public SourceUseReservations Uses { get; }

    /// <summary>Acceptance of the logical operation this hydration was selected for.</summary>
    public NativeAcceptance Acceptance { get; }

    /// <summary>The risk this governance belongs to.</summary>
    public Uuid RiskId => _riskId;

    /// <summary>The logical revision: the number of owner assignments and triggers of this risk.</summary>
    public long Revision => _revision;

    /// <summary>The latest owner assignment, or null when no owner was assigned.</summary>
    public RiskOwnerAssigned? Owner => _owner;
    public DomainEvent? Latest => _latest;
    public Uuid TenantId => _tenantId;
    public Uuid ProgramId => _programId;

    /// <summary>Checks that the owner can be assigned at the expected revision.</summary>
    public Result PrepareAssignOwner(long expectedRevision) => expectedRevision != _revision
        ? Result.Failure(CommandFailure.ForVersion(VersionedRecordRules.StaleRevision("risk governance", _revision))
            .ToRequestError())
        : Held();

    /// <summary>Fences a source-history decision against the exact command owner cut it observed.</summary>
    public Result PrepareTrigger(long expectedRevision, ulong expectedPhysicalPosition) =>
        expectedRevision == Revision && expectedPhysicalPosition == CommittedStreamPosition
            ? Held() : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The exact risk governance cut changed; retry trigger admission.", true));

    /// <summary>Assigns the owner as the root native fact of its operation.</summary>
    public Result AssignOwner(OperationProvenance operation, ImmutableContentRef ownerContent,
        ImmutableContentRef firstResponse, ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(ownerContent);
        if (operation.Owner != Stream || operation.OriginalExpectedRevision is not { } expected)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "An owner assignment is a root operation of its own risk governance with an expected revision."));
        var prepared = PrepareAssignOwner((long)expected);
        if (!prepared.IsSuccess)
            return prepared;
        RaiseEvent(new RiskOwnerAssigned(_tenantId, _programId, _riskId, _revision + 1, ownerContent, operation,
            firstResponse, operationResult));
        return Result.Success;
    }

    /// <summary>Raises a reassessment trigger as the root native fact of its operation.</summary>
    public Result RaiseTrigger(OperationProvenance operation, Uuid triggerId, ImmutableContentRef triggerContent,
        ImmutableContentRef firstResponse, ImmutableContentRef operationResult,
        long expectedRevision, ulong expectedPhysicalPosition)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(triggerContent);
        if (operation.Owner != Stream || triggerId == Uuid.Empty)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A trigger requires its exact risk governance owner and semantic identity."));
        var prepared = PrepareTrigger(expectedRevision, expectedPhysicalPosition);
        if (!prepared.IsSuccess)
            return prepared;
        RaiseEvent(new RiskReassessmentTriggered(_tenantId, _programId, _riskId, _revision + 1, triggerContent,
            operation, firstResponse, operationResult));
        return Result.Success;
    }

    /// <summary>Holds this owner's current state for a pending risk decision; the logical revision does not advance.</summary>
    public Result AuthorizeDecisionUse(OperationProvenance operation, ImmutableContentRef intent, long generation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(intent);
        if (operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "A use is granted on the held owner stream."));
        Uses.RequireForGrant(SourceUsePurpose.RiskDecision, operation, generation, Version, CommittedStreamPosition);
        RaiseEvent(new RiskGovernanceDecisionUseAuthorized(Stream, _revision, generation, intent, operation, null, null));
        return Result.Success;
    }

    /// <summary>Releases the use of a recorded or canceled risk decision, or fences it when it was never granted.</summary>
    public Result SettleDecisionUse(OperationProvenance operation, ImmutableContentRef intent, long generation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(intent);
        if (operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "A use is settled on the held owner stream."));
        Uses.RequireForAppend(SourceUsePurpose.RiskDecision, operation, generation, Version, CommittedStreamPosition);
        RaiseEvent(new RiskGovernanceDecisionUseSettled(Stream, _revision, generation, intent, operation, null, null));
        return Result.Success;
    }

    protected override void Apply(DomainEvent ev)
    {
        base.Apply(ev);
        Uses.ObserveOwnerFact(ev);
    }

    Result Held() => Uses.HasActiveUse
        ? Result.Failure(new RequestError(RequestErrorKind.Conflict,
            "A pending risk decision relies on this risk's owner and triggers; retry after it is recorded or refused.", true))
        : Result.Success;

    void Apply(RiskOwnerAssigned ev)
    {
        Acceptance.Observe(ev);
        _owner = ev;
        Advance(ev);
    }

    void Apply(RiskReassessmentTriggered ev)
    {
        Acceptance.Observe(ev);
        Advance(ev);
    }

    void Advance(DomainEvent fact)
    {
        _revision++;
        _latest = fact;
    }
}
