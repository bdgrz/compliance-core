using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Models;
using Badger.Features.SourceUse.Processes;
using Badger.Features.SourceUse.Services;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Remediation.Processes;

/// <summary>Deterministic identities and provenance of the finding closure and child materialization processes.</summary>
static class FindingClosureEffects
{
    public const string ProcessName = "FindingClosureProcess";
    public const string MaterializationProcessName = "IndependentChildMaterialization";

    /// <summary>The command id the process driver derives for a receiver step of the closure root fact.</summary>
    public static Uuid ReceiverCommandId(Uuid rootSourceEventId, string receiver, string? target, string episode) =>
        EffectIdentity.CommandId(rootSourceEventId, $"{ProcessName}:{receiver}", target ?? "-", episode);

    /// <summary>The stream key of an action; the closure process acquires and settles in this canonical order.</summary>
    public static string ActionKey(Uuid tenantId, Uuid programId, Uuid findingId, Uuid actionId) =>
        CorrectiveAction.IdentityOf(tenantId, programId, findingId, actionId).ToString();

    /// <summary>The reservation key of one action use of a closure operation.</summary>
    public static ReservationKey UseKey(ClosureIntent intent, EventStreamAddress action) => new(
        intent.Header.RootOperationId, intent.Header.FirstOwner, intent.ParentGeneration, action,
        SourceUseReservations.PurposeName(SourceUsePurpose.FindingClosure));

    /// <summary>Provenance of a closure receiver fact: it copies the root header of the frozen closure intent.</summary>
    public static OperationProvenance Child(Uuid commandId, string commandKind, Uuid causationEventId,
        DurableIntentHeader header, EventStreamAddress owner, DateTimeOffset acceptedAt) =>
        SourceUseReceiverSupport.Child(commandId, commandKind, causationEventId, header, owner, acceptedAt);
}
