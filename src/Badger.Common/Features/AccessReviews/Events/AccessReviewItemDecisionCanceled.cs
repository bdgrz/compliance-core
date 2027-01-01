using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.AccessReviews.Events;

/// <summary>
///     The item's fence against a canceled bulk decision batch: from this fact a delayed hold or apply of the batch is
///     refused, including for an item that was never held. It does not advance the item's revision and clears no
///     hold; the matching settlement does that afterwards.
/// </summary>
[Discriminator("bdgrz.access-review-item.access-review-item-decision-canceled", 1)]
public sealed record AccessReviewItemDecisionCanceled(Uuid TenantId, Uuid CampaignId, Uuid ItemId,
    EventStreamAddress Owner, long Revision, long Generation, ImmutableContentRef Intent,
    ImmutableContentRef? SourceProofs, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
