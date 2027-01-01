using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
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
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessControl.Processes;

/// <summary>Deterministic identities, keys and provenance of the engagement personal decision process.</summary>
static class EngagementPersonalDecisionEffects
{
    public const string ProcessName = "EngagementPersonalDecisionProcess";

    /// <summary>The only generation of a personal decision; a canceled decision is never retried under its identity.</summary>
    public const long Generation = ServiceEngagementIndependence.DecisionGeneration;

    /// <summary>The realm of platform content: staff, duty designation and rule catalog facts.</summary>
    public const string PlatformRealm = "bdgrz";

    /// <summary>The schema of the ratified rule version content a partner evaluation relied on.</summary>
    public const string RatifiedRulesSchema = "PartnerIndependenceEvaluationRecorded.RatifiedRulesContent.v1";

    /// <summary>The schema of the ratification content held in the ratification catalog requirement.</summary>
    public const string RatificationSchema = "independence-rule-ratification-view.v1";

    /// <summary>The schema of the partner evaluation content.</summary>
    public const string EvaluationSchema = "PartnerIndependenceEvaluationRecorded.EvaluationContent.v1";

    /// <summary>The schema of the management acknowledgement content.</summary>
    public const string AcknowledgementSchema = "EngagementManagementAcknowledged.AcknowledgementContent.v1";

    /// <summary>The command id the process driver derives for a receiver step of the root admission.</summary>
    public static Uuid ReceiverCommandId(Uuid rootSourceEventId, string receiver, string? target, string episode) =>
        EffectIdentity.CommandId(rootSourceEventId, $"{ProcessName}:{receiver}", target ?? "-", episode);

    /// <summary>Provenance of a receiver fact: it copies the root header of the frozen intent.</summary>
    public static OperationProvenance Child(Uuid commandId, string commandKind, Uuid causationEventId,
        EngagementPersonalDecisionIntent intent, EventStreamAddress owner, DateTimeOffset acceptedAt) =>
        SourceUseReceiverSupport.Child(commandId, commandKind, causationEventId, intent.Header, owner, acceptedAt);

    /// <summary>The reservation key of the use a personal decision holds on one source owner.</summary>
    public static ReservationKey UseKey(Uuid decisionId, EventStreamAddress engagement, EventStreamAddress target) =>
        new(decisionId, engagement, (ulong)Generation, target,
            SourceUseReservations.PurposeName(SourceUsePurpose.EngagementPersonalDecision));

    /// <summary>The canonical sort key of a source owner stream.</summary>
    public static string StreamKey(EventStreamAddress stream) => $"{stream.Realm}/{stream.Area}/{stream.Resource}";

    /// <summary>The requirement of the intent that names one source owner stream, or null when none is required.</summary>
    public static SourceUseRequirement? RequirementOf(IReadOnlyList<SourceUseRequirement> requirements,
        EventStreamAddress target) => requirements.SingleOrDefault(requirement => requirement.SourceOwner == target);

    /// <summary>The requirement of the intent that names one owner area, or null when the kind does not require it.</summary>
    public static SourceUseRequirement? RequirementOf(IReadOnlyList<SourceUseRequirement> requirements, string area) =>
        requirements.SingleOrDefault(requirement => requirement.SourceOwner.Area == area);

    /// <summary>The acquire receiver that holds the owner of an area, in the order the process lists them.</summary>
    public static string? AcquireReceiver(string area) => area switch
    {
        ClientServiceIndependence.Area => nameof(AuthorizeClientServicePersonalDecisionUse),
        FirmStaffRecord.Area => nameof(AuthorizeFirmStaffRecordEngagementUse),
        FirmProfessionalDutyDesignation.Area => nameof(AuthorizeFirmProfessionalDutyDesignationEngagementUse),
        IndependenceRuleCatalog.Area => nameof(AuthorizeIndependenceRuleCatalogEngagementUse),
        IndependenceRuleRatificationCatalog.Area => nameof(AuthorizeIndependenceRuleRatificationCatalogEngagementUse),
        _ => null,
    };

    /// <summary>The areas of the acquire receivers in process order.</summary>
    public static IReadOnlyList<string> AcquireAreas { get; } =
    [
        ClientServiceIndependence.Area,
        FirmStaffRecord.Area,
        FirmProfessionalDutyDesignation.Area,
        IndependenceRuleCatalog.Area,
        IndependenceRuleRatificationCatalog.Area,
    ];
}
