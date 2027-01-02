using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Evaluations.Events;

/// <summary>The end of an evaluation that was never accepted. No later fact can follow it.</summary>
[Discriminator("bdgrz.control.evaluation.cancelled", 1)]
public sealed record ControlEvaluationCancelled(Uuid TenantId, Uuid ProgramId, Uuid ControlId, Uuid EvaluationId,
    long Revision, string Rationale, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
