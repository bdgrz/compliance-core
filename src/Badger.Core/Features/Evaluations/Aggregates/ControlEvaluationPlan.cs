using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Evaluations.Commands;
using Badger.Features.Evaluations.Events;
using Badger.Features.Evaluations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Evaluations.Aggregates;

/// <summary>Bounded current authority of one control's evaluation-plan line; history is immutable read composition.</summary>
public sealed class ControlEvaluationPlan : Aggregate
{
    public const string Area = "control-evaluation-plans";
    readonly Uuid _tenantId;
    ControlEvaluationPlanVersionDefined? _latest;

    public ControlEvaluationPlan(Uuid tenantId, Uuid programId, Uuid controlId, Uuid selectedLogicalId = default)
        : base(controlId, new EventStreamAddress(tenantId.ToString(), Area, controlId.ToString()))
    {
        _tenantId = tenantId;
        RequestedProgramId = programId;
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<ControlEvaluationPlanVersionDefined>(ApplyFact);
    }

    public Uuid TenantId => _tenantId;
    public Uuid RequestedProgramId { get; }
    public Uuid ProgramId => _latest?.ProgramId ?? RequestedProgramId;
    public long Revision => _latest?.Version ?? 0;
    public ControlEvaluationPlanVersionDefined? Latest => _latest;
    public NativeAcceptance Acceptance { get; }

    /// <summary>The stable operation identity for the existing wire contract's original expected version.</summary>
    public static Uuid OperationId(Uuid tenant, Uuid program, Uuid control, long expectedVersion) =>
        ControlEvaluationPlanIdentity.For(tenant, program, control, expectedVersion);

    public Result PrepareDefine(long expectedVersion) => ProgramId != RequestedProgramId
        ? Result.Failure(new RequestError(RequestErrorKind.NotFound, "The control evaluation plan was not found."))
        : expectedVersion != Revision
            ? Result.Failure(new RequestError(RequestErrorKind.Conflict,
                $"Reload the control evaluation plan. Current version: {Revision}."))
            : Result.Success;

    public Result Define(OperationProvenance operation, Uuid controlVersionId, ImmutableContentRef content,
        ImmutableContentRef firstResponse, ImmutableContentRef operationResult)
    {
        if (operation.OriginalExpectedRevision is not { } expected || expected > (ulong)long.MaxValue)
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "The original native revision is required."));
        if (controlVersionId == Uuid.Empty)
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "The plan must name the exact control version it evaluates."));
        var prepared = PrepareDefine((long)expected);
        if (!prepared.IsSuccess)
            return prepared;
        if (!NativeOwnerHistory.IsOwnRoot(this, operation, nameof(DefineControlEvaluationPlan), (ulong)Revision))
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "The plan definition has another native root."));
        RaiseEvent(new ControlEvaluationPlanVersionDefined(_tenantId, ProgramId, Id, controlVersionId,
            operation.LogicalId, Revision + 1, content, operation, firstResponse, operationResult));
        return Result.Success;
    }

    void ApplyFact(ControlEvaluationPlanVersionDefined fact)
    {
        Acceptance.Observe(fact);

        _latest = fact;
    }
}
