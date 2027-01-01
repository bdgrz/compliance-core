using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.Operations.Models;

/// <summary>One planned control's current plan, display identifier, and occurrences through a horizon.</summary>
public sealed record PlannedControlOccurrences(Uuid ControlId, ControlOperatingPlanView Plan,
    string Identifier, IReadOnlyList<ControlOccurrenceView> Occurrences);
