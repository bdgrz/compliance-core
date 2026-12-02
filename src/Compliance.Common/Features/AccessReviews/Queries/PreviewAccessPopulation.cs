using Cntryl.Portia;
using Bdgrz.Compliance.Features.AccessReviews.Contracts;
using Bdgrz.Compliance.Features.AccessReviews.Models;
namespace Bdgrz.Compliance.Features.AccessReviews.Queries;

/// <summary>Shows invalid, duplicate, incomplete, and ambiguous facts and the derived effective access before acceptance.</summary>
[Discriminator("bdgrz.access_population.preview", 1)]
public sealed record PreviewAccessPopulation(Uuid TenantId, Uuid PopulationId)
    : IReadOnlyRequest, IRequest<AccessPopulationPreview>, IAccessReviewRequest, ICallable;
