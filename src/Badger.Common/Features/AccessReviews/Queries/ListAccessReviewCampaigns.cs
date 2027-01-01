using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AccessReviews.Models;
namespace Badger.Features.AccessReviews.Queries;

/// <summary>Lists campaigns, newest launch first.</summary>
[Discriminator("bdgrz.access_review.campaign.list", 1)]
public sealed record ListAccessReviewCampaigns(Uuid TenantId, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<AccessReviewCampaignSummaryView>>, IAccessReviewRequest, ICallable;
