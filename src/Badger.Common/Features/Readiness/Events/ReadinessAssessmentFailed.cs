using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Readiness.Events;

/// <summary>
///     An admitted run ended without an assessment because it can never be computed. The fact releases the pending
///     adoption generation, so a new run or a decision on the latest assessment is admitted again, and it fences a
///     delayed adoption of this run. <c>Reason</c> states why the computation was refused.
/// </summary>
[Discriminator("bdgrz.program-readiness.readiness-assessment-failed", 1)]
public sealed record ReadinessAssessmentFailed(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, string Reason, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
