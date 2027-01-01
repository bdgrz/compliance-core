using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Examinations.Contracts;
using Badger.Features.Examinations.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.Examinations.Projections;

/// <summary>Verified native historical lookup outside the compact command owner.</summary>
public sealed class ExaminationEngagementHistorySnapshot
{
    internal ExaminationEngagementHistorySnapshot(ExaminationEngagement owner, IReadOnlyList<DomainEvent> facts,
        IReadOnlyDictionary<Uuid, ImmutableContentRef> baselines)
    {
        Facts = Array.AsReadOnly(facts.ToArray());
        Baselines = baselines;
        Cut = ExaminationEngagementPreparedCut.Capture(owner);
    }
    public IReadOnlyList<DomainEvent> Facts { get; }
    internal IReadOnlyDictionary<Uuid, ImmutableContentRef> Baselines { get; }
    internal ExaminationEngagementPreparedCut Cut { get; }
    public ImmutableContentRef? BaselineContent(Uuid id) => Baselines.GetValueOrDefault(id);
    public DomainEvent? BaselineFact(Uuid id) => Facts.FirstOrDefault(fact =>
        fact is IExaminationEngagementFact source && source.BaselineId == id);
}
