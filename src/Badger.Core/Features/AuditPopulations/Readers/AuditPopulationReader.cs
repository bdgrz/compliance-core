using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPopulations.History;
using Badger.Features.AuditPopulations.Projections;
using Badger.Features.Content.Contracts;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.AuditPopulations.Aggregates;
namespace Badger.Features.AuditPopulations.Readers;

/// <summary>Composes verified complete views at their exact physical/native owner cut.</summary>
public sealed class AuditPopulationReader(IAggregateReader reader, IDomainEventReader events,
    IImmutableContentStore content, ISourceFactResolver resolver)
{
    public async Task<AuditPopulationReadSnapshot> ReadAsync(Uuid tenantId, Uuid programId, Uuid populationId,
        CancellationToken ct = default) => await ReadAsync(await reader.HydrateAsync(new AuditPopulation(tenantId,
            programId, populationId), ct).ConfigureAwait(false), ct).ConfigureAwait(false);
    public Task<AuditPopulationReadSnapshot> ReadAsync(AuditPopulation owner, CancellationToken ct = default) =>
        AuditPopulationHistory.ReadAsync(events, content, resolver, owner, ct);
}
