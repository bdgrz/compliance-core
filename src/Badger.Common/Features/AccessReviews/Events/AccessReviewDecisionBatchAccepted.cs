using Cntryl.Portia;
using Badger.Features.AccessReviews.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.AccessReviews.Events;

/// <summary>
///     The batch owner materialized the admitted batch at logical revision zero from the exact admitted
///     <see cref="BulkAccessDecisionIntent" />. Nothing is reconstructed from current campaign or item state.
/// </summary>
[Discriminator("bdgrz.access-review-decision-batch.access-review-decision-batch-accepted", 1)]
public sealed record AccessReviewDecisionBatchAccepted(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, INativeOperationFact;
