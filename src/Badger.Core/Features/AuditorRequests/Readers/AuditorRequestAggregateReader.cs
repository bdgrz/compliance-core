using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AuditorRequests.Aggregates;
using Badger.Features.Work.Commands;
namespace Badger.Features.AuditorRequests.Readers;

/// <summary>Validates the entire exact native prefix on every installed hydration, before accepted retry or fresh work.</summary>
public sealed class AuditorRequestAggregateReader(IAggregateReader inner, IDomainEventReader events) : IAggregateReader
{
    public async ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate, CancellationToken ct = default)
        where TAggregate : Aggregate
    {
        ArgumentNullException.ThrowIfNull(aggregate);
        var owner = await inner.HydrateAsync(aggregate, ct).ConfigureAwait(false);
        if (owner is AuditorRequest request)
            _ = await AuditorRequestHistory.ReadAsync(events, request, ct).ConfigureAwait(false);
        return owner;
    }
}
