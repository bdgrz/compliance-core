using Cntryl.Portia;

namespace Badger.Features.Criteria.Projections;

interface IRuntimeCriteriaCatalogProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEventRecord source, IProjectorContext context, CancellationToken ct);
}
