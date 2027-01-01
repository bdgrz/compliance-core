using Badger.Features.Criteria.Projections;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Projectors;

/// <summary>Indexes the independently owned criteria facts in source order.</summary>
sealed partial class RuntimeCriteriaCatalogProjector(IRuntimeCriteriaCatalogProjection projection)
    : IProjector, IProjectorHandler<DomainEvent>
{
    internal const string WorkloadName = "RuntimeCriteriaCatalogV1";

    public async ValueTask<Result> HandleAsync(IProjectorContext<DomainEvent> context, CancellationToken ct)
    {
        await projection.ApplyAsync(context.Source, context, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
