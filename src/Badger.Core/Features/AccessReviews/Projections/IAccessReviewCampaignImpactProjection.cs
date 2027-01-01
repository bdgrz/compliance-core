using Cntryl.Portia;
namespace Badger.Features.AccessReviews.Projections;

public interface IAccessReviewCampaignImpactProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
