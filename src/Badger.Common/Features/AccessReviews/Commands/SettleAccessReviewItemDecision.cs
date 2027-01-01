using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceUse.Contracts;
using Badger.Features.SourceUse.Models;
namespace Badger.Features.AccessReviews.Commands;

/// <summary>
///     Settles the item's bulk decision use after the batch published (<c>irreversible_decision</c>, which makes the
///     item's provisional decision visible) or after the item fence of a canceled batch (<c>canceled</c>), even when
///     the use was never acquired so a delayed hold is refused. The receiver resolves the terminal fact from the
///     batch and never infers a cancellation from missing native state.
/// </summary>
[Discriminator("bdgrz.access-review-item.settle-decision", 1)]
public sealed record SettleAccessReviewItemDecision(Uuid CommandId, NativeFactReference Source,
    EventStreamAddress Target, Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent,
    Uuid ItemId, Uuid CampaignId, Uuid DecisionBatchId, SourceUseSettlementDisposition Disposition)
    : ISourceUseSettlement, IAccessReviewReceiver
{
    [System.Text.Json.Serialization.JsonIgnore]
    public Uuid SourceOwnerId => ItemId;

    Uuid IIdentifiedRequest.RequestId => CommandId;
}
