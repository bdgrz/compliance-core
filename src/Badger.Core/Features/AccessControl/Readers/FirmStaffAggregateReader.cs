using Cntryl.Portia;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.UserIdentities.Handlers;
using Badger.Features.Workforce.Models;
namespace Badger.Features.AccessControl.Readers;

/// <summary>Finalizes staff native and use history before current reads, retries and appends.</summary>
public sealed class FirmStaffAggregateReader(IAggregateReader inner, IDomainEventReader events) : IAggregateReader
{
    public async ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate, CancellationToken ct = default)
        where TAggregate : Aggregate
    {
        ArgumentNullException.ThrowIfNull(aggregate);
        var owner = await inner.HydrateAsync(aggregate, ct).ConfigureAwait(false);
        if (owner is FirmStaffRecord staff)
            _ = await FirmStaffHistory.ReadAsync(events, staff, ct).ConfigureAwait(false);
        else if (owner is FirmStaffIdentityClaim claim)
            await FirmStaffHistory.VerifyClaimAsync(events, claim, ct).ConfigureAwait(false);
        return owner;
    }
}
