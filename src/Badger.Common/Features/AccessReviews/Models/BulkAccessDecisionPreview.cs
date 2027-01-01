using Cntryl.Portia;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Processes.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.AccessReviews.Models;

/// <summary>
///     The items a bulk decision would record and the items it cannot. A bulk decision must name
///     exactly the eligible items and present <c>PreviewToken</c>.
/// </summary>
public sealed record BulkAccessDecisionPreview(Uuid CampaignId, long Revision, string Decision,
    IReadOnlyList<AccessReviewItemView> Eligible, IReadOnlyList<BulkAccessDecisionRejection> Rejected,
    string PreviewToken);
