using Cntryl.Portia;
using Badger.Features.AccessControl.History;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.UserIdentities.Handlers;
using Badger.Features.Workforce.Models;
namespace Badger.Features.AccessControl.Readers;

/// <summary>Finalizes full designation receipts before current reads, native retries or appends.</summary>
public sealed class ProfessionalDutyAggregateReader(IAggregateReader inner, IDomainEventReader events) : IAggregateReader
{
    public async ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate, CancellationToken ct = default)
        where TAggregate : Aggregate
    {
        ArgumentNullException.ThrowIfNull(aggregate);
        var owner = await inner.HydrateAsync(aggregate, ct).ConfigureAwait(false);
        if (owner is FirmProfessionalDutyDesignation designation)
            _ = await ProfessionalDutyHistory.ReadAsync(events, designation, ct).ConfigureAwait(false);
        return owner;
    }
}
