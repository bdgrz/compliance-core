using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Versioning.Rules;
using Badger.Features.Versioning.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Operations.Events;
using Badger.Features.Proofs.Models;
using Badger.Features.SourceUse.Handlers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Operations.Aggregates;

/// <summary>
///     One control's operating plan line in one program: proposals and independent approvals of immutable plan
///     versions. Its logical revision counts the facts of this line only and is independent of every occurrence. The
///     complete plan content of each fact is verified immutable content, so the line's rules over that content are
///     decided by the caller from <see cref="ControlOperatingPlanLine" /> and re-checked here against the revision.
/// </summary>
public sealed class ControlOperatingPlan : Aggregate
{
    /// <summary>Stream area of every control operating plan line (the realm is the tenant).</summary>
    public const string Area = "control-operating-plans";

    readonly Uuid _tenantId;
    readonly Uuid _programId;
    readonly Uuid _controlId;
    DomainEvent? _latest;
    long _revision;
    Uuid? _pending;

    /// <summary>Opens the plan line of one control, selecting the logical operation to resolve.</summary>
    public ControlOperatingPlan(Uuid tenantId, Uuid programId, Uuid controlId, Uuid selectedLogicalId = default)
        : base(ControlOccurrenceIdentity.PlanLineOf(tenantId, programId, controlId),
            new EventStreamAddress(tenantId.ToString(), Area,
                ControlOccurrenceIdentity.PlanLineOf(tenantId, programId, controlId).ToString()))
    {
        (_tenantId, _programId, _controlId) = (tenantId, programId, controlId);
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<ControlOperatingPlanProposed>(Apply);
        On<ControlOperatingPlanApproved>(Apply);
    }

    /// <summary>Acceptance of the logical operation this hydration was selected for.</summary>
    public NativeAcceptance Acceptance { get; }

    /// <summary>The tenant of this exact owner.</summary>
    public Uuid TenantId => _tenantId;

    /// <summary>The program this line belongs to.</summary>
    public Uuid ProgramId => _programId;

    /// <summary>The control this line plans.</summary>
    public Uuid ControlId => _controlId;

    /// <summary>The logical revision: the number of facts on this line.</summary>
    public long Revision => _revision;

    /// <summary>The plan version waiting for approval, once proposed.</summary>
    public Uuid? PendingPlanVersionId => _pending;

    /// <summary>The latest exact native fact at this command cut.</summary>
    public DomainEvent? Latest => _latest;

    /// <summary>
    ///     Checks the proposal guards without raising anything. A pending plan is ended only by a proposal that names
    ///     it, so the line always has at most one plan that can be approved and never stays locked by one that cannot.
    /// </summary>
    public Result PrepareProposal(long expectedRevision, Uuid? replacesPlanVersionId = null)
    {
        if (expectedRevision != _revision)
            return Stale();
        if (replacesPlanVersionId == _pending)
            return Result.Success;
        return Result.Failure(new RequestError(RequestErrorKind.Conflict, _pending is null
            ? "The operating plan to replace is not pending approval."
            : "An operating plan is already pending approval for this control."));
    }

    /// <summary>
    ///     Proposes a plan version as the root native fact of its operation, ending the pending plan it names.
    /// </summary>
    public Result Propose(OperationProvenance operation, ImmutableContentRef planContent,
        ImmutableContentRef firstResponse, ImmutableContentRef operationResult, Uuid? replacesPlanVersionId = null)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(planContent);
        if (operation.Owner != Stream || operation.OriginalExpectedRevision is not { } expected)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A proposal is a root operation of its own plan line with an expected revision."));
        if (operation.LogicalId == Uuid.Empty)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A proposal names its plan version."));
        if (AlreadyAccepted(operation))
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "This operation was already accepted on this control's plan line."));
        var prepared = PrepareProposal((long)expected, replacesPlanVersionId);
        if (!prepared.IsSuccess)
            return prepared;
        RaiseEvent(new ControlOperatingPlanProposed(_tenantId, _programId, _controlId, _revision + 1, planContent,
            operation, firstResponse, operationResult, replacesPlanVersionId));
        return Result.Success;
    }

    /// <summary>Checks the approval guards without raising anything.</summary>
    public Result PrepareApproval(long expectedRevision, Uuid planVersionId)
    {
        if (_pending != planVersionId)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The operating plan is not pending approval."));
        return expectedRevision == _revision ? Result.Success : Stale();
    }

    /// <summary>Approves the pending plan version as the root native fact of its operation.</summary>
    public Result Approve(OperationProvenance operation, Uuid planVersionId, Uuid approverMemberId,
        ActorReference approvedBy, DateTimeOffset approvedAt, string rationale, Uuid? waiverId,
        ImmutableContentRef reassignmentsManifest, ImmutableContentRef firstResponse,
        ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(reassignmentsManifest);
        if (operation.Owner != Stream || operation.OriginalExpectedRevision is not { } expected)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "An approval is a root operation of its own plan line with an expected revision."));
        if (AlreadyAccepted(operation))
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "This operation was already accepted on this control's plan line."));
        var prepared = PrepareApproval((long)expected, planVersionId);
        if (!prepared.IsSuccess)
            return prepared;
        RaiseEvent(new ControlOperatingPlanApproved(_tenantId, _programId, _controlId, _revision + 1, planVersionId,
            approverMemberId, approvedBy, approvedAt, rationale, waiverId, reassignmentsManifest, operation,
            firstResponse, operationResult));
        return Result.Success;
    }

    void Apply(ControlOperatingPlanProposed ev)
    {
        Acceptance.Observe(ev);

        _revision = ev.Revision;
        _pending = ev.Operation.LogicalId;
        _latest = ev;
    }

    void Apply(ControlOperatingPlanApproved ev)
    {
        Acceptance.Observe(ev);

        _revision = ev.Revision;
        _pending = null;
        _latest = ev;
    }

    bool AlreadyAccepted(OperationProvenance operation) =>
        Acceptance.SelectedFact is not null && operation.LogicalId == Acceptance.SelectedLogicalId;

    Result Stale() => Result.Failure(VersionedRecordRules.StaleRevision("control operating plan", _revision)
        .ToRequestError());
}
