using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceUse.Contracts;
using Badger.Features.SourceUse.Models;
namespace Badger.Features.AccessReviews.Events;

/// <summary>
///     The bulk decision use of one item ended. <paramref name="Disposition" /> is the one the verified terminal batch
///     fact requires: <c>irreversible_decision</c> after the batch published, which makes the item's provisional
///     decision of the batch visible, or <c>canceled</c> after the item fence, which keeps it hidden forever. A
///     settlement before any hold fences the key against a late hold.
/// </summary>
[Discriminator("bdgrz.access-review-item.access-review-item-decision-settled", 1)]
public sealed record AccessReviewItemDecisionSettled(Uuid TenantId, Uuid CampaignId, Uuid ItemId,
    EventStreamAddress Owner, long Revision, long Generation, ImmutableContentRef Intent,
    ImmutableContentRef? SourceProofs, SourceUseSettlementDisposition Disposition, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, ISourceUseFact;
