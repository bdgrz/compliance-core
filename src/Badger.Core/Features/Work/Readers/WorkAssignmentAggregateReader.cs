using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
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
using Badger.Features.Work.History;
using Badger.Features.Work.Aggregates;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Work.Readers;

/// <summary>Checks the full native prefix before reads, original receipt resolution and writes.</summary>
public sealed class WorkAssignmentAggregateReader(IAggregateReader inner, IDomainEventReader events) : IAggregateReader
{
    public async ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate, CancellationToken ct = default) where TAggregate : Aggregate
    {
        var owner = await inner.HydrateAsync(aggregate, ct).ConfigureAwait(false);
        if (owner is WorkItemAssignment assignment)
            _ = await WorkAssignmentNativeHistory.ReadAsync(events, assignment, ct).ConfigureAwait(false);
        return owner;
    }
}
