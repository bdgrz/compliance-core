using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.SourceUse.Contracts;
namespace Badger.Features.AccessReviews.Events;

/// <summary>
///     The exact pinned head of one item is held for a campaign completion. The use does not advance the item's
///     public revision; <paramref name="Revision" /> is the held revision.
/// </summary>
[Discriminator("bdgrz.access-review-item.access-review-item-campaign-completion-use-authorized", 1)]
public sealed record AccessReviewItemCampaignCompletionUseAuthorized(Uuid TenantId, Uuid CampaignId, Uuid ItemId,
    EventStreamAddress Owner, long Revision, long Generation, ImmutableContentRef Intent,
    ImmutableContentRef? SourceProofs, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, ISourceUseFact;
