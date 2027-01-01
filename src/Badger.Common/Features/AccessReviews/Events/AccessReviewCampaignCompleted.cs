using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.AccessReviews.Events;

/// <summary>
///     The campaign was completed with its final immutable snapshot, after every item was held and its exact
///     decision, remediation and exception proof was verified. <paramref name="ItemCompletionProofs" /> is the
///     complete proof set; <paramref name="OperationResult" /> is the original typed completion result.
/// </summary>
[Discriminator("bdgrz.access_review.campaign.completed", 2)]
public sealed record AccessReviewCampaignCompleted(Uuid TenantId, Uuid CampaignId, long Revision,
    ImmutableContentRef CompletionContent, OperationProvenance Operation, long CampaignGeneration,
    ImmutableContentRef ItemCompletionProofs, ImmutableContentRef Intent, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
