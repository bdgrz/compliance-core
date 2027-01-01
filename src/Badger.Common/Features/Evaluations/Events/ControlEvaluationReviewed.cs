using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.Evaluations.Events;

/// <summary>
///     The independent review decision on the submitted round. <paramref name="Decision" /> (accepted, rejected or
///     changes_requested) decides the lifecycle of the evaluation; the complete decision is verified immutable content.
/// </summary>
[Discriminator("bdgrz.control.evaluation.reviewed", 2)]
public sealed record ControlEvaluationReviewed(Uuid TenantId, Uuid ProgramId, Uuid ControlId, Uuid EvaluationId,
    long Revision, string Decision, ImmutableContentRef ReviewContent, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
