using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPopulations.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AuditPopulations.Aggregates;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.AuditPopulations.Projections;

/// <summary>Complete transient reconciliation and history at an exact compact owner cut.</summary>
public sealed record AuditPopulationReadSnapshot(AuditPopulation Owner, AuditPopulationRules Rules, IReadOnlyList<DomainEvent> Facts)
{
    public AuditPopulationView? View => Rules.Current;
}
