using Cntryl.Portia;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AccessReviews.Models;
namespace Badger.Features.AccessReviews.Queries;

/// <summary>Shows invalid, duplicate, incomplete, and ambiguous facts and the derived effective access before acceptance.</summary>
[Discriminator("bdgrz.access_population.preview", 1)]
public sealed record PreviewAccessPopulation(Uuid TenantId, Uuid PopulationId)
    : IReadOnlyRequest, IRequest<AccessPopulationPreview>, IAccessReviewRequest, ICallable;
