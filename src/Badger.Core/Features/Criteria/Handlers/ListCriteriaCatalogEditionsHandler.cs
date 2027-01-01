using Badger.Features.Criteria.Models;
using Badger.Features.Criteria.Queries;
using Badger.Features.Criteria.Readers;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Handlers;

/// <summary>Reads the bounded runtime edition directory.</summary>
public sealed class ListCriteriaCatalogEditionsHandler(IRuntimeCriteriaCatalogReader catalog)
    : IRequestHandler<ListCriteriaCatalogEditions, IReadOnlyList<CriteriaCatalogEdition>>
{
    public ValueTask<Result<IReadOnlyList<CriteriaCatalogEdition>>> HandleAsync(
        IRequestContext<ListCriteriaCatalogEditions> context, CancellationToken ct) =>
        catalog.ListLegacyEditionsAsync(context.Request.TenantId, ct);
}
