using Cntryl.Portia;
using Badger.Features.AccessReviews.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.AccessReviews.Events;

/// <summary>
///     Every selected item was fenced and the batch is canceled; no decision of it is ever published.
///     <paramref name="SourceProofs" /> is the complete set of <see cref="BulkItemFenceProof" />.
/// </summary>
[Discriminator("bdgrz.access-review-decision-batch.access-review-decision-batch-canceled", 1)]
public sealed record AccessReviewDecisionBatchCanceled(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, INativeOperationFact;
