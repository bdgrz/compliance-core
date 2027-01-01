using Cntryl.Portia;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AccessReviews.Models;
namespace Badger.Features.AccessReviews.Queries;

/// <summary>
///     Reads a campaign. A member without the access-review permission sees only the items
///     assigned to them, and nothing when none are.
/// </summary>
[Discriminator("bdgrz.access_review.campaign.get", 1)]
public sealed record GetAccessReviewCampaign(Uuid TenantId, Uuid CampaignId)
    : IReadOnlyRequest, IRequest<AccessReviewCampaignView>, IAccessReviewParticipantRequest, ICallable;
