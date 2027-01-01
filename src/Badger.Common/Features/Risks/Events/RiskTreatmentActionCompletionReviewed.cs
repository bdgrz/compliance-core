using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
namespace Badger.Features.Risks.Events;

/// <summary>
///     The decision of a completion review, appended by <c>RiskActionCompletionReviewProcess</c> once every cited
///     evidence request is held. <paramref name="Intent" /> is the frozen <see cref="RiskActionCompletionReviewIntent" />.
/// </summary>
[Discriminator("bdgrz.risk.treatment_action.completion_reviewed", 2)]
public sealed record RiskTreatmentActionCompletionReviewed(Uuid TenantId, Uuid ProgramId, Uuid RiskId, long Revision,
    Uuid ActionId, Uuid DecisionId, string Outcome, string Rationale, ActorReference Reviewer,
    DateTimeOffset ReviewedAt, Uuid? SeparationOfDutiesWaiverId, OperationProvenance Operation,
    ImmutableContentRef Intent, ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, INativeOperationFact;
