using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.History;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Programs.Aggregates;
using Badger.Features.UserIdentities.Handlers;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Programs.Readers;

/// <summary>Finalizes the exact native program prefix for explicit reads, accepted retries and executor hydration.</summary>
public sealed class ProgramAggregateReader(IAggregateReader inner, IDomainEventReader events) : IAggregateReader
{
    public async ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate, CancellationToken ct = default)
        where TAggregate : Aggregate
    {
        ArgumentNullException.ThrowIfNull(aggregate);
        TAggregate owner;
        try
        {
            owner = await inner.HydrateAsync(aggregate, ct).ConfigureAwait(false);
            if (owner is ComplianceProgram program)
                _ = await ProgramHistory.ReadAsync(events, program, ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            return owner;
        }
        catch (ImmutableContentIntegrityException)
        {
            ct.ThrowIfCancellationRequested();
            throw;
        }
        catch (InvalidOperationException error) when (aggregate is ComplianceProgram)
        {
            ct.ThrowIfCancellationRequested();
            throw new ImmutableContentIntegrityException("The program cannot hydrate its native transition: " + error.Message);
        }
    }
}
