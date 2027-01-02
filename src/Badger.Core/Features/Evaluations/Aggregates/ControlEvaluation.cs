using System.Globalization;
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
using Badger.Features.Evaluations.History;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evaluations.Services;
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
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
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
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Versioning.Rules;
using Badger.Features.Versioning.Services;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Evaluations.Events;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Handlers;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceUse.Handlers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Commands;
namespace Badger.Features.Evaluations.Aggregates;

/// <summary>
///     One evaluation of one control: its start against an exact plan and control version, every step result, minor
///     deviation disposition, submitted round and independent review. Its identity is the evaluation id, so different
///     evaluations never share a stream and a retest is a new evaluation that names, but never rewrites, its
///     predecessor. Its logical revision counts the facts of this evaluation only. The product rules over step,
///     deviation, submission and review content are decided by the caller from <see cref="ControlEvaluationRules" /> and
///     re-checked here against the revision and the lifecycle.
/// </summary>
public sealed class ControlEvaluation : Aggregate
{
    /// <summary>Stream area of every control evaluation (the realm is the tenant).</summary>
    public const string Area = "control-evaluations";

    readonly Uuid _tenantId;
    DomainEvent? _latest;
    ControlEvaluationReviewed? _acceptingReview;
    ControlEvaluationStarted? _started;
    Uuid _programId;
    Uuid _controlId;
    string _lifecycle = string.Empty;
    long _revision;

    /// <summary>
    ///     Opens the evaluation with a known id, selecting the logical operation to resolve. The program and control
    ///     are learned from the start fact, so a request that names another program or control is recognizable.
    /// </summary>
    public ControlEvaluation(Uuid tenantId, Uuid evaluationId, Uuid selectedLogicalId = default)
        : base(evaluationId, new EventStreamAddress(tenantId.ToString(), Area, evaluationId.ToString()))
    {
        _tenantId = tenantId;
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<ControlEvaluationStarted>(Apply);
        On<ControlEvaluationStepRecorded>(Apply);
        On<ControlEvaluationDeviationDisposed>(Apply);
        On<ControlEvaluationSubmitted>(Apply);
        On<ControlEvaluationReviewed>(Apply);
        On<ControlEvaluationCancelled>(Apply);
    }

    /// <summary>
    ///     The identity of an evaluation's n-th retest (1-based). A retest may start only after the one before it ended,
    ///     and both an accepted review and a cancellation are final, so every caller that may start a retest derives the
    ///     same stream and its single start fact decides between them.
    /// </summary>
    public static Uuid RetestIdFor(Uuid predecessorId, int attempt)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(attempt, 1);
        return Uuid.CreateVersion5(predecessorId, "retest-" + attempt.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Acceptance of the logical operation this hydration was selected for.</summary>
    public NativeAcceptance Acceptance { get; }

    /// <summary>The program this evaluation belongs to; empty before the start.</summary>
    public Uuid ProgramId => _programId;

    internal Uuid TenantId => _tenantId;

    /// <summary>The control this evaluation evaluates; empty before the start.</summary>
    public Uuid ControlId => _controlId;

    /// <summary>Whether the evaluation was started for this program and control.</summary>
    public bool Belongs(Uuid programId, Uuid controlId) =>
        _started is not null && _programId == programId && _controlId == controlId;

    /// <summary>The logical revision: the number of facts of this evaluation.</summary>
    public long Revision => _revision;

    /// <summary>The start fact, once recorded.</summary>
    public ControlEvaluationStarted? Started => _started;

    /// <summary>The lifecycle: empty before the start, then in_progress, submitted, accepted or cancelled.</summary>
    public string Lifecycle => _lifecycle;

    /// <summary>The latest native fact of this evaluation.</summary>
    public DomainEvent? Latest => _latest;

    internal EvaluationReplayCut ReplayCut { get; } = new();

    /// <summary>The fact that accepted the evaluation, once it is accepted.</summary>
    public ControlEvaluationReviewed? AcceptingReview => _acceptingReview;

    /// <summary>Checks the start guard without raising anything.</summary>
    public Result PrepareStart() => _started is null
        ? Result.Success
        : Result.Failure(new RequestError(RequestErrorKind.Conflict, "The evaluation was already started."));

    /// <summary>Starts the evaluation as the root native fact of its own stream.</summary>
    public Result Start(OperationProvenance operation, Uuid programId, Uuid controlId, Uuid controlVersionId,
        Uuid planVersionId, long planVersion,
        ImmutableContentRef stepsManifest, Uuid evaluatorMemberId, ActorReference startedBy, DateTimeOffset startedAt,
        Uuid? retestOfEvaluationId, NativeFactReference? retestPredecessor, ImmutableContentRef retestDeviationIds,
        ImmutableContentRef firstResponse, ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(stepsManifest);
        ArgumentNullException.ThrowIfNull(retestDeviationIds);
        if (operation.Owner != Stream || operation.OriginalExpectedRevision is not null || operation.LogicalId != Id)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A start is the root operation that creates its own evaluation."));
        var prepared = PrepareStart();
        if (!prepared.IsSuccess)
            return prepared;
        var cut = ReplayCut.Require(this, Acceptance, operation);
        if (!cut.IsSuccess)
            return cut;
        RaiseEvent(new ControlEvaluationStarted(_tenantId, programId, controlId, Id, 1, controlVersionId,
            planVersionId, planVersion, stepsManifest, evaluatorMemberId, startedBy, startedAt, retestOfEvaluationId,
            retestPredecessor, retestDeviationIds, operation, firstResponse, operationResult));
        return Result.Success;
    }

    /// <summary>Checks the guard of evaluator work (a step result, a disposition or a submission).</summary>
    public Result PrepareWork(long expectedRevision)
    {
        if (_started is null)
            return NotFound();
        if (expectedRevision != _revision)
            return Stale();
        return _lifecycle == ControlEvaluationStates.InProgress
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The evaluation is not open for evaluator work."));
    }

    /// <summary>Records a step result as the root native fact of its operation.</summary>
    public Result RecordStep(OperationProvenance operation, Uuid stepId, ImmutableContentRef result,
        ImmutableContentRef? deviation, ImmutableContentRef firstResponse, ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(firstResponse);
        var prepared = PrepareRoot(operation);
        if (!prepared.IsSuccess)
            return prepared;
        RaiseEvent(new ControlEvaluationStepRecorded(_tenantId, _programId, _controlId, Id, _revision + 1, stepId,
            result, deviation, operation, firstResponse, operationResult));
        return Result.Success;
    }

    /// <summary>Records a minor deviation's disposition as the root native fact of its operation.</summary>
    public Result DisposeDeviation(OperationProvenance operation, Uuid deviationId, string disposition, string rationale,
        Uuid? waiverId, ImmutableContentRef firstResponse, ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(firstResponse);
        var prepared = PrepareRoot(operation);
        if (!prepared.IsSuccess)
            return prepared;
        RaiseEvent(new ControlEvaluationDeviationDisposed(_tenantId, _programId, _controlId, Id, _revision + 1,
            deviationId, disposition, rationale.Trim(), waiverId, operation, firstResponse, operationResult));
        return Result.Success;
    }

    /// <summary>Submits the round as the root native fact of its operation.</summary>
    public Result Submit(OperationProvenance operation, ImmutableContentRef submission,
        ImmutableContentRef firstResponse, ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(submission);
        ArgumentNullException.ThrowIfNull(firstResponse);
        var prepared = PrepareRoot(operation);
        if (!prepared.IsSuccess)
            return prepared;
        RaiseEvent(new ControlEvaluationSubmitted(_tenantId, _programId, _controlId, Id, _revision + 1, submission,
            operation, firstResponse, operationResult));
        return Result.Success;
    }

    /// <summary>Checks the guard of an independent review.</summary>
    public Result PrepareReview(long expectedRevision)
    {
        if (_started is null)
            return NotFound();
        if (expectedRevision != _revision)
            return Stale();
        return _lifecycle == ControlEvaluationStates.Submitted
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The evaluation has no submission awaiting review."));
    }

    /// <summary>Reviews the submitted round as the root native fact of its operation.</summary>
    public Result Review(OperationProvenance operation, string decision, ImmutableContentRef review,
        ImmutableContentRef firstResponse, ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(review);
        ArgumentNullException.ThrowIfNull(firstResponse);
        if (operation.Owner != Stream || operation.OriginalExpectedRevision is not { } expected)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A review is a root operation of its own evaluation with an expected revision."));
        var prepared = PrepareReview((long)expected);
        if (!prepared.IsSuccess)
            return prepared;
        var cut = ReplayCut.Require(this, Acceptance, operation);
        if (!cut.IsSuccess)
            return cut;
        RaiseEvent(new ControlEvaluationReviewed(_tenantId, _programId, _controlId, Id, _revision + 1, decision, review,
            operation, firstResponse, operationResult));
        return Result.Success;
    }

    /// <summary>Checks the guard of a cancellation: an accepted evaluation is final.</summary>
    public Result PrepareCancel(long expectedRevision)
    {
        if (_started is null)
            return NotFound();
        if (expectedRevision != _revision)
            return Stale();
        return _lifecycle is ControlEvaluationStates.InProgress or ControlEvaluationStates.Submitted
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "Only an evaluation without an accepted review can be cancelled."));
    }

    /// <summary>Ends the evaluation as the root native fact of its operation.</summary>
    public Result Cancel(OperationProvenance operation, string rationale, ImmutableContentRef firstResponse,
        ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(firstResponse);
        if (operation.Owner != Stream || operation.OriginalExpectedRevision is not { } expected ||
            string.IsNullOrWhiteSpace(rationale))
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A cancellation is a root operation of its own evaluation with an expected revision and a rationale."));
        var prepared = PrepareCancel((long)expected);
        if (!prepared.IsSuccess)
            return prepared;
        var cut = ReplayCut.Require(this, Acceptance, operation);
        if (!cut.IsSuccess)
            return cut;
        RaiseEvent(new ControlEvaluationCancelled(_tenantId, _programId, _controlId, Id, _revision + 1,
            rationale.Trim(), operation, firstResponse, operationResult));
        return Result.Success;
    }

    Result PrepareRoot(OperationProvenance operation)
    {
        if (operation.Owner != Stream || operation.OriginalExpectedRevision is not { } expected)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "Evaluator work is a root operation of its own evaluation with an expected revision."));
        var prepared = PrepareWork((long)expected);
        return prepared.IsSuccess ? ReplayCut.Require(this, Acceptance, operation) : prepared;
    }

    void Apply(ControlEvaluationStarted ev)
    {
        Acceptance.Observe(ev);
        _started = ev;
        (_programId, _controlId) = (ev.ProgramId, ev.ControlId);
        _lifecycle = ControlEvaluationStates.InProgress;
        Advance(ev);
    }

    void Apply(ControlEvaluationStepRecorded ev)
    {
        Acceptance.Observe(ev);
        Advance(ev);
    }

    void Apply(ControlEvaluationDeviationDisposed ev)
    {
        Acceptance.Observe(ev);
        Advance(ev);
    }

    void Apply(ControlEvaluationSubmitted ev)
    {
        Acceptance.Observe(ev);
        _lifecycle = ControlEvaluationStates.Submitted;
        Advance(ev);
    }

    void Apply(ControlEvaluationReviewed ev)
    {
        Acceptance.Observe(ev);
        _acceptingReview = ev.Decision == ControlEvaluationStates.Accepted ? ev : null;
        _lifecycle = ev.Decision == ControlEvaluationStates.Accepted
            ? ControlEvaluationStates.Accepted
            : ControlEvaluationStates.InProgress;
        Advance(ev);
    }

    void Apply(ControlEvaluationCancelled ev)
    {
        Acceptance.Observe(ev);
        _lifecycle = ControlEvaluationStates.Cancelled;
        Advance(ev);
    }

    void Advance(DomainEvent ev)
    {
        _revision++;
        _latest = ev;
    }

    protected override void Apply(DomainEvent ev)
    {
        base.Apply(ev);
        ReplayCut.Observe(ev);
    }

    static Result NotFound() => Result.Failure(new RequestError(RequestErrorKind.NotFound,
        "The control evaluation was not found."));

    Result Stale() => Result.Failure(VersionedRecordRules.StaleRevision("control evaluation", _revision)
        .ToRequestError());
}
