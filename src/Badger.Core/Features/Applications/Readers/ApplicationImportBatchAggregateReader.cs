using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.History;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Applications.Aggregates;
namespace Badger.Features.Applications.Readers;

/// <summary>Verifies complete batch prefix before a default read, accepted retry or finalized selected append.</summary>
public sealed class ApplicationImportBatchAggregateReader(IAggregateReader inner, IDomainEventReader events) : IAggregateReader
{
    public async ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate, CancellationToken ct = default)
        where TAggregate : Aggregate
    {
        ArgumentNullException.ThrowIfNull(aggregate);
        var owner = await inner.HydrateAsync(aggregate, ct).ConfigureAwait(false);
        if (owner is ApplicationImportBatch batch)
            _ = await ApplicationImportBatchHistory.ReadAsync(events, batch, ct).ConfigureAwait(false);
        return owner;
    }
}
