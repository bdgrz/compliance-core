using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.History;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.Work.Authorizers;
using Badger.Features.Workforce.Models;
namespace Badger.Features.UserIdentities.Readers;

/// <summary>Finalizes complete identity and email prefixes for explicit reads and executor-internal hydration.</summary>
public sealed class IdentityOwnerAggregateReader(IAggregateReader inner, IDomainEventReader events) : IAggregateReader
{
    public async ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate, CancellationToken ct = default)
        where TAggregate : Aggregate
    {
        ArgumentNullException.ThrowIfNull(aggregate);
        var owner = await inner.HydrateAsync(aggregate, ct).ConfigureAwait(false);
        if (owner is UserIdentity identity)
            _ = await UserIdentityHistory.ReadAsync(events, identity, ct).ConfigureAwait(false);
        else if (owner is EmailAddress address)
            _ = await EmailAddressHistory.ReadAsync(events, address, ct).ConfigureAwait(false);
        return owner;
    }
}
