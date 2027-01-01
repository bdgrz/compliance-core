using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Readiness.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.Readiness.Events;

/// <summary>
///     The management readiness decision was recorded once every gap plan was held. <c>DecisionContent</c> is the
///     complete <see cref="ReadinessDecisionView" />, <c>DecisionProofs</c> the complete manifest of the held gap plan
///     proofs, and <c>OperationResult</c> the original typed result of the decision command.
/// </summary>
[Discriminator("bdgrz.readiness.decision.recorded", 1)]
public sealed record ReadinessDecisionRecorded(Uuid TenantId, Uuid ProgramId, long Revision,
    ImmutableContentRef DecisionContent, OperationProvenance Operation, Uuid AssessmentId, Uuid DecisionId,
    ImmutableContentRef DecisionProofs, ImmutableContentRef Intent, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
