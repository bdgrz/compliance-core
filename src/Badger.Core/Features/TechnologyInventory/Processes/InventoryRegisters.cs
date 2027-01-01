using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.TechnologyInventory.Processes;

/// <summary>
///     Locations and operational processes each live in their own owner stream inside one tenant area, so one
///     projection serves both. Active-name uniqueness is decided on separate name-claim owners, never inside a shared
///     register stream.
/// </summary>
static class InventoryRegisters
{
    public const string Area = "inventory-registers";
    public const string ManualSource = "manual";

    public static EventStreamAddress LocationAddress(Uuid tenantId, Uuid locationId) =>
        new(tenantId.ToString(), Area, $"location-{locationId}");

    public static EventStreamAddress OperationalProcessAddress(Uuid tenantId, Uuid processId) =>
        new(tenantId.ToString(), Area, $"operational-process-{processId}");

    public static EventStreamPattern TenantPattern(Uuid tenantId) =>
        EventStreamPattern.ForPattern(tenantId.ToString(), Area);
}
