using Cntryl.Portia;
using Badger.Features.PolicyDistribution.Queries;
namespace Badger.Features.AccessReviews.Contracts;

/// <summary>A tenant-scoped access-review request; it requires the access-review permission.</summary>
public interface IAccessReviewRequest : IRequestBase
{
    Uuid TenantId { get; }
}
