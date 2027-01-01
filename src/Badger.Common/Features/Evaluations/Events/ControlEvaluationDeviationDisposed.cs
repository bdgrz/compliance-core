using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Evaluations.Events;

/// <summary>The disposition of one minor deviation of one evaluation.</summary>
[Discriminator("bdgrz.control.evaluation.deviation_disposed", 2)]
public sealed record ControlEvaluationDeviationDisposed(Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    Uuid EvaluationId, long Revision, Uuid DeviationId, string Disposition, string Rationale, Uuid? WaiverId,
    OperationProvenance Operation, ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, INativeOperationFact;
