using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evaluations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Evaluations.Aggregates;
namespace Badger.Features.Evaluations.Readers;

/// <summary>Finalizes the full native evaluation prefix before explicit or executor-internal hydration returns.</summary>
public sealed class EvaluationAggregateReader(IAggregateReader inner, IDomainEventReader events) : IAggregateReader
{
    public async ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate, CancellationToken ct = default)
        where TAggregate : Aggregate
    {
        var owner = await inner.HydrateAsync(aggregate, ct).ConfigureAwait(false);
        if (owner is ControlEvaluation evaluation)
            _ = await ControlEvaluationHistory.ReadAsync(events, evaluation, ct).ConfigureAwait(false);
        return owner;
    }
}
