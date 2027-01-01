using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AccessReviews.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.AccessReviews.Commands;

/// <summary>
///     Publishes every provisional decision of the batch as one fact. <paramref name="ItemDecisionProofs" /> is the
///     complete set of <see cref="BulkItemDecisionProof" /> (exact item event and position); the receiver verifies
///     each against the item streams and refuses a partial or changed set.
/// </summary>
[Discriminator("bdgrz.access-review-decision-batch.publish", 1)]
public sealed record PublishAccessReviewDecisionBatch(Uuid CommandId, NativeFactReference Source,
    EventStreamAddress Target, Uuid OperationId, long Generation, long? ExpectedRevision,
    ImmutableContentRef Intent, Uuid DecisionBatchId, ImmutableContentRef ItemDecisionProofs)
    : IRequest<ReceiverOutcome>, IAccessReviewReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
