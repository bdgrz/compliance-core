using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.SourceUse.Contracts;
using Badger.Features.SourceUse.Models;
namespace Badger.Features.AccessReviews.Events;

/// <summary>
///     The campaign completion use of one item ended. <paramref name="Disposition" /> is the one the verified terminal
///     campaign fact requires: <c>parent_closed</c> keeps the item closed against every later change (the closure
///     fence), <c>canceled</c> clears only this use after the parent cancellation fence. A settlement before any
///     grant fences the key against late acquisition.
/// </summary>
[Discriminator("bdgrz.access-review-item.access-review-item-campaign-completion-use-settled", 1)]
public sealed record AccessReviewItemCampaignCompletionUseSettled(Uuid TenantId, Uuid CampaignId, Uuid ItemId,
    EventStreamAddress Owner, long Revision, long Generation, ImmutableContentRef Intent,
    ImmutableContentRef? SourceProofs, SourceUseSettlementDisposition Disposition, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, ISourceUseFact;
