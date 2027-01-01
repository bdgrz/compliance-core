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
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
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
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Readiness.Aggregates;
using Badger.Features.Readiness.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Readiness.Processes;

/// <summary>Deterministic identities and provenance of the readiness run and readiness decision processes.</summary>
static class ReadinessEffects
{
    public const string RunProcessName = "ReadinessRunProcess";
    public const string DecisionProcessName = "ReadinessDecisionProcess";

    /// <summary>The command id the decision process driver derives for a receiver step of the decision root fact.</summary>
    public static Uuid DecisionReceiverCommandId(Uuid rootSourceEventId, string receiver, string? target, string episode) =>
        EffectIdentity.CommandId(rootSourceEventId, $"{DecisionProcessName}:{receiver}", target ?? "-", episode);

    /// <summary>The stream key of a gap plan; the decision process acquires and settles in this canonical order.</summary>
    public static string GapKey(Uuid tenantId, Uuid programId, Uuid gapId) =>
        ReadinessGapPlan.IdentityOf(tenantId, programId, gapId).ToString();

    /// <summary>The reservation key of one gap plan use of a decision operation.</summary>
    public static ReservationKey UseKey(ReadinessDecisionIntent intent, long generation, EventStreamAddress plan) => new(
        intent.Header.RootOperationId, intent.Header.FirstOwner, (ulong)generation, plan,
        SourceUseReservations.PurposeName(SourceUsePurpose.ReadinessDecision));

    /// <summary>Provenance of a receiver fact: it copies the root header of the frozen intent.</summary>
    public static OperationProvenance Child(Uuid commandId, string commandKind, Uuid causationEventId,
        DurableIntentHeader header, EventStreamAddress owner, DateTimeOffset acceptedAt) =>
        SourceUseReceiverSupport.Child(commandId, commandKind, causationEventId, header, owner, acceptedAt);
}
