using Badger.Features.Criteria.Models;
using Badger.Features.Criteria.Queries;
using Badger.Features.Criteria.Readers;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Handlers;

/// <summary>Reads one source-qualified page of edition disclosures.</summary>
public sealed class ListRuntimeCriteriaDisclosuresHandler(IRuntimeCriteriaCatalogReader reader)
    : IRequestHandler<ListRuntimeCriteriaDisclosures, RuntimeCriteriaDisclosurePage>
{
    public ValueTask<Result<RuntimeCriteriaDisclosurePage>> HandleAsync(
        IRequestContext<ListRuntimeCriteriaDisclosures> context, CancellationToken ct)
    {
        var request = context.Request;
        return reader.ListDisclosuresAsync(request.TenantId, request.EditionId, request.Limit,
            request.Cursor, ct);
    }
}
