using Cntryl.Portia;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AccessReviews.Models;
namespace Badger.Features.AccessReviews.Queries;

/// <summary>Explains an accepted population against approved expectations without deciding any item.</summary>
[Discriminator("bdgrz.access_population.variance.get", 1)]
public sealed record GetAccessVariance(Uuid TenantId, Uuid PopulationId)
    : IReadOnlyRequest, IRequest<AccessVarianceView>, IAccessReviewRequest, ICallable;
