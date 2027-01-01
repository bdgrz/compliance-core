using Cntryl.Portia;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.History;
using Badger.Features.Work.Aggregates;
namespace Badger.Features.Work.Readers;

/// <summary>Finalizes full actual source prefix before any technical or operator mutation can append.</summary>
public sealed class WorkDigestAggregateReader(IAggregateReader inner, IDomainEventReader events, ISourceFactResolver sources) : IAggregateReader
{
    public async ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate, CancellationToken ct = default)
        where TAggregate : Aggregate
    {
        var hydrated = await inner.HydrateAsync(aggregate, ct).ConfigureAwait(false);
        if (hydrated is WorkDigestDispatch dispatch)
            _ = await WorkDigestDispatchHistory.ReadAsync(events, dispatch, ct).ConfigureAwait(false);
        else if (hydrated is WeeklyWorkDigest { DeliveryMode: false } weekly)
            _ = await WeeklyWorkDigestHistory.ReadAsync(events, sources, weekly, ct).ConfigureAwait(false);
        return hydrated;
    }
}
