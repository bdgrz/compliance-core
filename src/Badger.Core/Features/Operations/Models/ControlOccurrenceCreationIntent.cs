using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.NativeOperations.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Operations.Models;

/// <summary>
///     The complete frozen terms of one occurrence creation. Every generator freezes exactly these values before it
///     selects a window; <paramref name="OccurrenceId" /> derives solely from the tenant, program, control and
///     <paramref name="Window" />. <paramref name="PlanProof" /> is the plan approval fact that put
///     <paramref name="PlanVersionId" /> into effect. Two intents for one window that differ in plan, holders,
///     reviewer or trigger conflict; generator, period and selection time never do.
/// </summary>
public sealed record ControlOccurrenceCreationIntent(DurableIntentHeader Header, Uuid TenantId, Uuid ProgramId,
    Uuid ControlId, Uuid OccurrenceId, ControlBusinessWindow Window, Uuid PlanVersionId,
    NativeFactReference PlanProof, OperatingHolder Owner, OperatingHolder? BackupOwner, Uuid ReviewerMemberId,
    string Trigger, DateTimeOffset SelectedAt)
{
    /// <summary>Schema of the content written to the immutable store.</summary>
    public const string Schema = "control-occurrence-creation-intent.v1";

    /// <summary>The trigger every recurring period selection freezes.</summary>
    public const string RecurringTrigger = "recurring_schedule";

    /// <summary>True when both intents create the same occurrence: same window, plan version, holders, reviewer and trigger.</summary>
    public bool SameTermsAs(ControlOccurrenceCreationIntent other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return TenantId == other.TenantId && ProgramId == other.ProgramId && ControlId == other.ControlId &&
               OccurrenceId == other.OccurrenceId && Window == other.Window && PlanVersionId == other.PlanVersionId &&
               Owner == other.Owner && BackupOwner == other.BackupOwner &&
               ReviewerMemberId == other.ReviewerMemberId && string.Equals(Trigger, other.Trigger,
                   StringComparison.Ordinal);
    }
}
