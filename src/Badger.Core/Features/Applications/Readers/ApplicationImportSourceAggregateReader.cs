using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.History;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Applications.Aggregates;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Applications.Readers;

/// <summary>Validates the actual complete source prefix before ordinary reads, accepted retry and selected appends.</summary>
public sealed class ApplicationImportSourceAggregateReader(IAggregateReader inner, IDomainEventReader events) : IAggregateReader
{
    public async ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate, CancellationToken ct = default)
        where TAggregate : Aggregate
    {
        ArgumentNullException.ThrowIfNull(aggregate);
        var owner = await inner.HydrateAsync(aggregate, ct).ConfigureAwait(false);
        if (owner is ApplicationImportSource source)
            _ = await ApplicationImportSourceHistory.ReadAsync(events, source, ct).ConfigureAwait(false);
        return owner;
    }
}
