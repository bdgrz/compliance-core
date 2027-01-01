using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Incidents.Aggregates;
using Badger.Features.Incidents.Models;
namespace Badger.Features.Incidents.Projections;

/// <summary>Explicit verified read composition; not aggregate state or a compatibility owner surface.</summary>
public sealed record ComplianceIncidentReadSnapshot(ComplianceIncident Owner, ComplianceIncidentRules Rules,
    ComplianceIncidentCurrentAuthority? Authority, IReadOnlyList<DomainEvent> Facts)
{
    public ComplianceIncidentView? View => Rules.Current;
}
