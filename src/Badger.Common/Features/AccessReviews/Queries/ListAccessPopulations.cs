using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AccessReviews.Models;
namespace Badger.Features.AccessReviews.Queries;

/// <summary>Lists one system instance's populations, newest observation first.</summary>
[Discriminator("bdgrz.access_population.list", 1)]
public sealed record ListAccessPopulations(Uuid TenantId, Uuid SystemInstanceId,
    int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<AccessPopulationSummaryView>>, IAccessReviewRequest, ICallable;
