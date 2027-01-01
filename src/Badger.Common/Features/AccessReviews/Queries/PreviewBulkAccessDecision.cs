using Cntryl.Portia;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AccessReviews.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Retention.Models;
namespace Badger.Features.AccessReviews.Queries;

/// <summary>Previews a bulk decision for the acting reviewer without recording it.</summary>
[Discriminator("bdgrz.access_review.decision.bulk_preview", 1)]
public sealed record PreviewBulkAccessDecision(Uuid TenantId, Uuid CampaignId,
    IReadOnlyList<Uuid> ItemIds, string Decision)
    : IRequest<BulkAccessDecisionPreview>, IAccessReviewParticipantRequest, ICallable;
