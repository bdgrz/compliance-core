using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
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
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Events;
using Badger.Features.SourceUse.Handlers;
using Badger.Features.SourceUse.Contracts;
using Badger.Features.SourceUse.Models;
using Badger.Features.SourceUse.Services;
namespace Badger.Features.Risks.Aggregates;

/// <summary>
///     The treatment assertion line of one risk and one control: at most one pending proposal and at most one accepted
///     version at a time. Accepting a proposal supersedes the previously accepted version of the same control; a
///     retirement only retires the accepted treatment it names and never a newer successor. The logical revision counts
///     the facts of this line only, so lines of different risks or controls are independent owners.
/// </summary>
public sealed class RiskTreatmentAssertion : Aggregate, ISourceUseOwner
{
    /// <summary>Stream area of every control treatment assertion line (the realm is the tenant).</summary>
    public const string Area = "risk-control-treatments";

    /// <summary>The identity owner type of a control treatment assertion line.</summary>
    public const string OwnerType = "RiskTreatmentAssertion";

    readonly Uuid _tenantId;
    readonly Uuid _programId;
    readonly Uuid _riskId;
    readonly Uuid _controlId;
    RiskTreatmentLine? _pending;
    RiskTreatmentLine? _accepted;
    DomainEvent? _latest;
    readonly bool _replayOnly;
    long _revision;

    /// <summary>Opens one line, selecting the logical operation to resolve.</summary>
    public RiskTreatmentAssertion(Uuid tenantId, Uuid programId, Uuid riskId, Uuid controlId,
        Uuid selectedLogicalId = default)
        : base(IdentityOf(tenantId, programId, riskId, controlId), new EventStreamAddress(tenantId.ToString(), Area,
            IdentityOf(tenantId, programId, riskId, controlId).ToString()))
    {
        (_tenantId, _programId, _riskId, _controlId) = (tenantId, programId, riskId, controlId);
        Acceptance = new NativeAcceptance(selectedLogicalId);
        Uses = new SourceUseReservations(Stream);
        On<RiskControlTreatmentProposed>(Apply);
        On<RiskControlTreatmentReviewed>(Apply);
        On<RiskControlTreatmentRetired>(Apply);
        ObserveUses();
    }

    RiskTreatmentAssertion(Uuid tenant, Uuid program, Uuid risk, EventStreamAddress source, Uuid logical)
        : base(Uuid.Parse(source.Resource, System.Globalization.CultureInfo.InvariantCulture), source)
    {
        (_tenantId, _programId, _riskId, _controlId) = (tenant, program, risk, Uuid.Empty);
        _replayOnly = true;
        Acceptance = new NativeAcceptance(logical);
        Uses = new SourceUseReservations(Stream);
        On<RiskControlTreatmentProposed>(Apply);
        On<RiskControlTreatmentReviewed>(Apply);
        On<RiskControlTreatmentRetired>(Apply);
        ObserveUses();
    }

    internal static RiskTreatmentAssertion ForAcceptedReplay(Uuid tenant, Uuid program, Uuid risk,
        EventStreamAddress source, Uuid logical) => source.Realm == tenant.ToString() && source.Area == Area
            ? new RiskTreatmentAssertion(tenant, program, risk, source, logical)
            : throw new InvalidOperationException("An accepted assertion owner must belong to the exact requested tenant scope.");

    /// <summary>The identity of the line of a risk and control.</summary>
    public static Uuid IdentityOf(Uuid tenantId, Uuid programId, Uuid riskId, Uuid controlId) =>
        AggregateIdentity.Create(OwnerType, tenantId, programId, riskId, controlId);

    /// <summary>The risk decisions that hold this owner; while one does, the accepted treatment is not retired.</summary>
    public SourceUseReservations Uses { get; }

    /// <summary>Acceptance of the logical operation this hydration was selected for.</summary>
    public NativeAcceptance Acceptance { get; }

    /// <summary>The risk this line belongs to.</summary>
    public Uuid RiskId => _riskId;

    /// <summary>The control this line asserts treatment by.</summary>
    public Uuid ControlId => _controlId;

    /// <summary>The logical revision: the number of facts of this line.</summary>
    public long Revision => _revision;

    public DomainEvent? Latest => _latest;
    public Uuid TenantId => _tenantId;
    public Uuid ProgramId => _programId;
    public RiskTreatmentLine? Pending => _pending;
    public RiskTreatmentLine? Accepted => _accepted;

    /// <summary>Checks that a treatment can be proposed at the expected revision.</summary>
    public Result PreparePropose(long expectedRevision)
    {
        if (expectedRevision != _revision)
            return Stale();
        return Pending is not null
            ? Fail(CommandFailure.StateConflict("The control already has a pending treatment assertion for this risk."))
            : Result.Success;
    }

    /// <summary>Checks that the pending treatment can be reviewed at the expected revision.</summary>
    public Result PrepareReview(Uuid treatmentId, long expectedRevision)
    {
        if (Pending is not { } line || line.TreatmentId != treatmentId)
            return Fail(CommandFailure.MissingRecord("The risk control treatment was not found."));
        if (line.Status != RiskStates.TreatmentProposed)
            return Fail(CommandFailure.StateConflict("The control treatment has no pending assertion to review."));
        return expectedRevision != _revision ? Stale() : Result.Success;
    }

    /// <summary>Checks that the accepted treatment can be retired at the expected revision.</summary>
    public Result PrepareRetire(Uuid treatmentId, long expectedRevision)
    {
        if (Accepted is not { } line || line.TreatmentId != treatmentId)
            return Fail(CommandFailure.MissingRecord("The risk control treatment was not found."));
        if (expectedRevision != _revision)
            return Stale();
        if (line.Status != RiskStates.TreatmentAccepted)
            return Fail(CommandFailure.StateConflict("Only an accepted control treatment assertion can be retired."));
        return Uses.HasActiveUse
            ? Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "A pending risk decision relies on this control treatment; retry after it is recorded or refused.", true))
            : Result.Success;
    }

    /// <summary>Proposes a treatment as the root native fact of its operation; the logical id is the treatment id.</summary>
    public Result Propose(OperationProvenance operation, ImmutableContentRef treatmentContent, Uuid proposerMemberId,
        ImmutableContentRef firstResponse, ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(treatmentContent);
        var prepared = PrepareOwn(operation, PreparePropose);
        if (!prepared.IsSuccess)
            return prepared;
        RaiseEvent(new RiskControlTreatmentProposed(_tenantId, _programId, _riskId, _revision + 1, treatmentContent,
            proposerMemberId, operation, firstResponse, operationResult));
        return Result.Success;
    }

    /// <summary>Records the independent review of a treatment as the root native fact of its operation.</summary>
    public Result Review(OperationProvenance operation, Uuid treatmentId, string outcome, string rationale,
        ActorReference reviewer, DateTimeOffset reviewedAt, Uuid? waiverId, ImmutableContentRef firstResponse,
        ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(reviewer);
        var prepared = PrepareOwn(operation, expected => PrepareReview(treatmentId, expected));
        if (!prepared.IsSuccess)
            return prepared;
        if (reviewer.Kind == "member" && Uuid.TryParse(reviewer.Id, out var reviewerMemberId) &&
            reviewerMemberId == Pending!.ProposerMemberId && (waiverId is null || waiverId == Uuid.Empty))
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "A control treatment proposer cannot review their own assertion without a separation-of-duties waiver."));
        RaiseEvent(new RiskControlTreatmentReviewed(_tenantId, _programId, _riskId, _revision + 1, treatmentId,
            operation.LogicalId, outcome, rationale, reviewer, reviewedAt, waiverId, operation, firstResponse,
            operationResult));
        return Result.Success;
    }

    /// <summary>Retires the accepted treatment as the root native fact of its operation.</summary>
    public Result Retire(OperationProvenance operation, Uuid treatmentId, string rationale, ActorReference retiredBy,
        DateTimeOffset retiredAt, ImmutableContentRef firstResponse, ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(retiredBy);
        var prepared = PrepareOwn(operation, expected => PrepareRetire(treatmentId, expected));
        if (!prepared.IsSuccess)
            return prepared;
        RaiseEvent(new RiskControlTreatmentRetired(_tenantId, _programId, _riskId, _revision + 1, treatmentId,
            rationale, retiredBy, retiredAt, operation, firstResponse, operationResult));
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
        RaiseEvent(new RiskTreatmentDecisionUseAuthorized(Stream, _revision, generation, intent, operation, null, null));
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
        RaiseEvent(new RiskTreatmentDecisionUseSettled(Stream, _revision, generation, intent, operation, null, null));
        return Result.Success;
    }

    protected override void Apply(DomainEvent ev)
    {
        base.Apply(ev);
        Uses.ObserveOwnerFact(ev);
    }

    void ObserveUses()
    {
        On<RiskTreatmentDecisionUseAuthorized>(granted =>
        {
            Acceptance.Observe(granted);
            Uses.ApplyGranted(SourceUsePurpose.RiskDecision, granted);
        });
        On<RiskTreatmentDecisionUseSettled>(settled =>
        {
            Acceptance.Observe(settled);
            Uses.ApplySettled(SourceUsePurpose.RiskDecision, settled);
        });
    }

    void Apply(RiskControlTreatmentProposed ev)
    {
        Acceptance.Observe(ev);

        _pending = new RiskTreatmentLine(ev);
        Advance(ev);
    }

    void Apply(RiskControlTreatmentReviewed ev)
    {
        Acceptance.Observe(ev);
        var line = Pending!;
        line.Reviewed = ev;
        line.Status = ev.Outcome == RiskStates.Accept ? RiskStates.TreatmentAccepted : RiskStates.TreatmentRejected;
        if (ev.Outcome == RiskStates.Accept)
            _accepted = line;
        _pending = null;
        Advance(ev);
    }

    void Apply(RiskControlTreatmentRetired ev)
    {
        Acceptance.Observe(ev);
        var line = Accepted!;
        line.Retired = ev;
        line.Status = RiskStates.TreatmentRetired;
        _accepted = null;
        Advance(ev);
    }

    void Advance(DomainEvent fact)
    {
        _revision++;
        _latest = fact;
    }

    Result PrepareOwn(OperationProvenance operation, Func<long, Result> prepare)
    {
        if (_replayOnly || operation.Owner != Stream || operation.LogicalId != Acceptance.SelectedLogicalId ||
            operation.OriginalExpectedRevision is not { } expected)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A line write is a root operation of its own line with an expected revision."));
        if (operation.Actor is not { Kind: "member" } member || !Uuid.TryParse(member.Id, out var memberId) ||
            memberId == Uuid.Empty)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A line write requires a personal member."));
        return prepare((long)expected);
    }

    Result Stale() => Fail(CommandFailure.ForVersion(VersionedRecordRules.StaleRevision("risk control treatment",
        _revision)));

    static Result Fail(CommandFailure failure) => Result.Failure(failure.ToRequestError());
}
