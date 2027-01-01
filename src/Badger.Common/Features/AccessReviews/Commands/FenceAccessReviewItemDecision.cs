using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AccessReviews.Events;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.AccessReviews.Commands;

/// <summary>
///     Fences one item against a canceled batch, including an item the batch never held, so a delayed hold or apply
///     is refused before any hold is released. <paramref name="Source" /> is the batch's
///     <see cref="AccessReviewDecisionBatchCancellationAccepted" /> fact.
/// </summary>
[Discriminator("bdgrz.access-review-item.fence-decision", 1)]
public sealed record FenceAccessReviewItemDecision(Uuid CommandId, NativeFactReference Source,
    EventStreamAddress Target, Uuid OperationId, long Generation, long? ExpectedRevision,
    ImmutableContentRef Intent, Uuid CampaignId, Uuid ItemId, Uuid DecisionBatchId)
    : IRequest<ReceiverOutcome>, IAccessReviewReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
