using Cntryl.Portia;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AccessReviews.Models;
namespace Badger.Features.AccessReviews.Queries;

/// <summary>Reads a population draft or its accepted immutable snapshot.</summary>
[Discriminator("bdgrz.access_population.get", 1)]
public sealed record GetAccessPopulation(Uuid TenantId, Uuid PopulationId)
    : IReadOnlyRequest, IRequest<AccessPopulationView>, IAccessReviewRequest, ICallable;
