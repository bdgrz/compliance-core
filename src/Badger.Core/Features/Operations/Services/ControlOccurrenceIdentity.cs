using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Operations.Services;

/// <summary>
///     The one canonical identity of a control occurrence. It derives solely from the tenant, program, control and
///     canonical business window, so every generator and every plan version that names the same window names the same
///     occurrence.
/// </summary>
public static class ControlOccurrenceIdentity
{
    /// <summary>The identity owner type of an occurrence.</summary>
    public const string OwnerType = "ControlOccurrence";

    /// <summary>The identity owner type of a control's operating plan line.</summary>
    public const string PlanOwnerType = "ControlOperatingPlan";

    /// <summary>The occurrence id of a business window.</summary>
    public static Uuid Of(Uuid tenantId, Uuid programId, Uuid controlId, ControlBusinessWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        return AggregateIdentity.Create(OwnerType, tenantId, programId, controlId, window.CanonicalKey());
    }

    /// <summary>The calendar window of a recurring period; the end of the period is inclusive in the period model.</summary>
    public static ControlCalendarWindow WindowOf(ExpectedPeriod period) =>
        new(period.Start, period.End.AddDays(1));

    /// <summary>The identity of a control's operating plan line.</summary>
    public static Uuid PlanLineOf(Uuid tenantId, Uuid programId, Uuid controlId) =>
        AggregateIdentity.Create(PlanOwnerType, tenantId, programId, controlId);
}
