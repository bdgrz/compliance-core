using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.History;
using Badger.Features.Content.Contracts;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AuditPopulations.Aggregates;
namespace Badger.Features.AuditPopulations.Readers;

/// <summary>Finalizes the complete local/body/source history before either default or executor hydration becomes authoritative.</summary>
public sealed class AuditPopulationAggregateReader(IAggregateReader inner, IDomainEventReader events,
    IImmutableContentStore content, ISourceFactResolver resolver) : IAggregateReader
{
    public async ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate, CancellationToken ct = default) where TAggregate : Aggregate
    {
        var owner = await inner.HydrateAsync(aggregate, ct).ConfigureAwait(false);
        if (owner is AuditPopulation population)
            _ = await AuditPopulationHistory.ReadAsync(events, content, resolver, population, ct).ConfigureAwait(false);
        return owner;
    }
}
