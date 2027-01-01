using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Aggregates;
using Badger.Features.Applications.Events;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Cntryl.Portia;
namespace Badger.Features.Applications.Projections;

/// <summary>Complete read composition of the batch's facts and current row choices at one certified native cut.</summary>
public sealed class ApplicationImportBatchHistorySnapshot
{
    readonly ApplicationImportBatchPreparedCut _cut;
    readonly Dictionary<Uuid, ApplicationImportRowCorrelated> _correlations;
    internal ApplicationImportBatchHistorySnapshot(ApplicationImportBatch batch, IReadOnlyList<DomainEvent> facts,
        Dictionary<Uuid, ApplicationImportRowCorrelated> correlations)
    {
        _cut = ApplicationImportBatchPreparedCut.Capture(batch);
        Facts = Array.AsReadOnly(facts.ToArray());
        _correlations = [with(correlations)];
    }
    public IReadOnlyList<DomainEvent> Facts { get; }
    public IReadOnlyCollection<ApplicationImportRowCorrelated> Correlations => _correlations.Values;
    public ApplicationImportRowCorrelated? GetCorrelation(Uuid rowId) => _correlations.GetValueOrDefault(rowId);
    public DomainEvent? FactById(Uuid eventId) => Facts.SingleOrDefault(fact => fact.Metadata.EventId == eventId);
    public bool Matches(ApplicationImportBatch batch) => _cut.Matches(batch);
}
