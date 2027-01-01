using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessReviews.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.AccessReviews.Events;

/// <summary>
///     The campaign admitted a complete bulk decision: the exact campaign revision, the frozen
///     <see cref="BulkAccessDecisionIntent" /> (the preview token, the immutable selection with each item's frozen
///     head and the shared decision and rationale) and the original 202 acknowledgment. The batch is created from this
///     fact at its own revision zero, and a campaign completion drains it before it holds any item.
/// </summary>
[Discriminator("bdgrz.access-review-campaign.access-review-decision-batch-admitted", 1)]
public sealed record AccessReviewDecisionBatchAdmitted(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, INativeOperationFact;
