using Badger.Features.Criteria.Models;
using Badger.Features.Criteria.Queries;
using Badger.Features.Criteria.Readers;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Handlers;

/// <summary>Reads one criterion from the runtime source-cut directory.</summary>
public sealed class GetRuntimeCriteriaEntryHandler(IRuntimeCriteriaCatalogReader reader)
    : IRequestHandler<GetRuntimeCriteriaEntry, RuntimeCriteriaEntry>
{
    public ValueTask<Result<RuntimeCriteriaEntry>> HandleAsync(
        IRequestContext<GetRuntimeCriteriaEntry> context, CancellationToken ct) =>
        reader.GetEntryAsync(context.Request.EditionId, context.Request.Identifier, ct);
}
