using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Commands;
namespace Badger.Features.Risks.Events;

/// <summary>
///     A pending completion review ended before it recorded its decision. The fact is the local receiver fence: a
///     delayed <see cref="CompleteRiskTreatmentActionReview" /> sees it and does nothing, and only then are the
///     evidence uses settled. <paramref name="SourceProofs" /> is the failure proof.
/// </summary>
[Discriminator("bdgrz.risk-treatment-action.risk-treatment-action-completion-review-canceled", 1)]
public sealed record RiskTreatmentActionCompletionReviewCanceled(EventStreamAddress Owner, long Revision,
    long Generation, ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
