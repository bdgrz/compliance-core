using Badger.Features.Criteria.Contracts;
using Badger.Features.Criteria.Models;
using Badger.Features.Criteria.Queries;
using Badger.Features.Criteria.Readers;
using Badger.Features.Criteria.Services;
using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
namespace Badger.Features.Criteria.Handlers;

public sealed class ListCriteriaCatalogEntriesHandler(IRuntimeCriteriaCatalogReader catalog,
    ICriteriaTextOverlayReader overlays)
    : IRequestHandler<ListCriteriaCatalogEntries, Page<Criterion>>
{
    public ValueTask<Result<Page<Criterion>>> HandleAsync(
        IRequestContext<ListCriteriaCatalogEntries> context, CancellationToken ct)
    {
        var request = context.Request;
        return CriteriaCatalogEntriesPage.ReadAsync(catalog, overlays, request.TenantId,
            request.EditionId, request.Category, request.Kind, request.ParentIdentifier,
            request.Limit, request.Cursor, CriteriaTextOverlayPurpose.Display, ct);
    }
}
