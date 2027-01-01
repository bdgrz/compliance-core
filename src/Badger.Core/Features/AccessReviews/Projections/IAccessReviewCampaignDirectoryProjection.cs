using Cntryl.Portia;
namespace Badger.Features.AccessReviews.Projections;

public interface IAccessReviewCampaignDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
