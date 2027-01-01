using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessReviews.Commands;

/// <summary>
///     Trusted internal only. Cancels a pending completion whose authoritative proof permanently mismatches before the
///     irreversible closure, and fences every delayed local finalization of the generation. A completed closure
///     recovers forward and is never canceled. Source uses are settled only after this fence.
/// </summary>
[Discriminator("bdgrz.access-review-campaign.abort-completion", 1)]
public sealed record AbortAccessReviewCampaignCompletion(Uuid CommandId, Uuid OperationId, EventStreamAddress Target,
    long Generation, long ExpectedRevision, ImmutableContentRef FailureProof)
    : IRequest<ReceiverOutcome>, IAccessReviewReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
