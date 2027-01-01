using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Evaluations.Events;

/// <summary>
///     One submitted round of one evaluation. The complete submission, with the exact step results and deviations it
///     rests on, is verified immutable content.
/// </summary>
[Discriminator("bdgrz.control.evaluation.submitted", 2)]
public sealed record ControlEvaluationSubmitted(Uuid TenantId, Uuid ProgramId, Uuid ControlId, Uuid EvaluationId,
    long Revision, ImmutableContentRef SubmissionContent, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
