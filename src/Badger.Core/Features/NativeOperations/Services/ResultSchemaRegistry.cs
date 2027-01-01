using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization.Metadata;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Providers.Services;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessReviews.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Events;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.Providers.Models;
using Badger.Features.TechnologyInventory.Models;
namespace Badger.Features.NativeOperations.Services;

/// <summary>
/// Static allowlist from result schema name to the concrete source-generated serializer metadata. A schema string
/// supplied at runtime selects an entry here; it never instantiates a type by name.
/// </summary>
public static class ResultSchemaRegistry
{
    static readonly Dictionary<string, JsonTypeInfo> Entries = new(StringComparer.Ordinal)
    {
        [FirstResponses.Schema] = ComplianceCoreJsonContext.Default.FirstResponseDescriptor,
        ["operation-accepted-response.v1"] = ComplianceCoreJsonContext.Default.OperationAcceptedResponse,
        [UnitResult.Schema] = ComplianceCoreJsonContext.Default.UnitResult,
        ["operation-status-response.v1"] = ComplianceCoreJsonContext.Default.OperationStatusResponse,
        ["mutation-result-content.v1"] = ComplianceCoreJsonContext.Default.MutationResultContent,
        [AdministratorTransitionResponse.Schema] = ComplianceCoreJsonContext.Default.AdministratorTransitionResponse,
        [ApplicationInventoryOperations.ApplicationRegistrationSchema] =
            ComplianceCoreJsonContext.Default.ApplicationRegistration,
        [ApplicationInventoryOperations.SystemInstanceRegistrationSchema] =
            ComplianceCoreJsonContext.Default.SystemInstanceRegistration,
        [ApplicationImportContent.RegistrationSchema] = ComplianceCoreJsonContext.Default.ApplicationImportRegistration,
        ["FirmStaffChangeRecorded.StaffContent.v1"] = ComplianceCoreJsonContext.Default.FirmStaffMemberView,
        ["FirmProfessionalDutyDesignationRecorded.DesignationContent.v1"] =
            ComplianceCoreJsonContext.Default.FirmProfessionalDutyDesignationView,
        ["FirmProfessionalDutyDesignationRevoked.DesignationContent.v1"] =
            ComplianceCoreJsonContext.Default.FirmProfessionalDutyDesignationView,
        [IndependenceContent.ServiceSchema] = ComplianceCoreJsonContext.Default.NonattestServiceView,
        [IndependenceContent.EvaluationSchema] = ComplianceCoreJsonContext.Default.IndependenceEvaluationView,
        [IndependenceContent.EngagementSchema] = ComplianceCoreJsonContext.Default.ServiceEngagementView,
        [IndependenceContent.RevocationSchema] = ComplianceCoreJsonContext.Default.ServiceEngagementAcceptanceView,
        [EngagementAcceptanceEffects.ResultSchema] = ComplianceCoreJsonContext.Default.ServiceEngagementAcceptanceView,
        [EngagementAcceptanceEffects.AcceptanceSchema] = ComplianceCoreJsonContext.Default.ServiceEngagementAcceptanceView,
        [EngagementAcceptanceEffects.AssignedStaffSchema] = ComplianceCoreJsonContext.Default.FirmStaffMemberView,
        [EngagementAcceptanceEffects.PartnerStaffSchema] = ComplianceCoreJsonContext.Default.FirmStaffMemberView,
        [EngagementAcceptanceEffects.PartnerDesignationSchema] =
            ComplianceCoreJsonContext.Default.FirmProfessionalDutyDesignationView,
        [EngagementPersonalDecisionEffects.AcknowledgementSchema] =
            ComplianceCoreJsonContext.Default.EngagementManagementAcknowledgementView,
        [EngagementPersonalDecisionEffects.EvaluationSchema] =
            ComplianceCoreJsonContext.Default.PartnerIndependenceEvaluationView,
        [EngagementPersonalDecisionEffects.RatifiedRulesSchema] =
            ComplianceCoreJsonContext.Default.IndependenceRuleVersionView,
        [EngagementPersonalDecisionEffects.RatificationSchema] =
            ComplianceCoreJsonContext.Default.IndependenceRuleRatificationView,
        ["provider-registration.v1"] = ComplianceCoreJsonContext.Default.ProviderRegistration,
        ["technology-component-registration.v1"] = ComplianceCoreJsonContext.Default.TechnologyComponentRegistration,
        ["information-asset-registration.v1"] = ComplianceCoreJsonContext.Default.InformationAssetRegistration,
        ["data-flow-registration.v1"] = ComplianceCoreJsonContext.Default.DataFlowRegistration,
        ["location-registration.v1"] = ComplianceCoreJsonContext.Default.LocationRegistration,
        ["operational-process-registration.v1"] = ComplianceCoreJsonContext.Default.OperationalProcessRegistration,
        [ProviderAssuranceContent.ReportRegistrationSchema] = ComplianceCoreJsonContext.Default.AssuranceReportRegistration,
        [ProviderAssuranceContent.GapRegistrationSchema] = ComplianceCoreJsonContext.Default.ProviderCoverageGapRegistration,
        [ProviderAssuranceContent.ReviewRegistrationSchema] = ComplianceCoreJsonContext.Default.ProviderReviewRegistration,
        [AccessReviewContent.CampaignRegistrationSchema] = ComplianceCoreJsonContext.Default.AccessReviewCampaignRegistration,
        [AccessReviewContent.DecisionViewSchema] = ComplianceCoreJsonContext.Default.AccessDecisionView,
        [AccessReviewContent.ChangeViewSchema] = ComplianceCoreJsonContext.Default.AccessRemediationChangeView,
        [AccessReviewContent.VerificationViewSchema] = ComplianceCoreJsonContext.Default.AccessRemediationVerificationView,
        [AccessReviewContent.ExceptionViewSchema] = ComplianceCoreJsonContext.Default.AccessRemediationExceptionView,
        [AccessReviewContent.ReassignmentViewSchema] =
            ComplianceCoreJsonContext.Default.AccessReviewResponsibilityReassignmentView,
        [AccessReviewContent.CompletionViewSchema] = ComplianceCoreJsonContext.Default.AccessReviewCampaignCompletionView,
        [AccessReviewContent.BulkResultSchema] = ComplianceCoreJsonContext.Default.BulkAccessDecisionResult,
        ["PolicyCampaignLaunched.Registration.v1"] = ComplianceCoreJsonContext.Default.CampaignRegistration,
        ["PolicyCampaignAudienceAmended.Reconciliation.v1"] =
            ComplianceCoreJsonContext.Default.CampaignReconciliationView,
        ["PolicyAcknowledgementRecorded.Acknowledgement.v1"] =
            ComplianceCoreJsonContext.Default.CampaignAcknowledgementView,
        ["TrainingCompletionRecorded.Completion.v1"] = ComplianceCoreJsonContext.Default.CampaignCompletionView,
        ["CampaignWaiverApproved.Waiver.v1"] = ComplianceCoreJsonContext.Default.CampaignWaiverView,
        ["PolicyCampaignClosed.Campaign.v1"] = ComplianceCoreJsonContext.Default.CampaignView,
        ["TrainingRequirementDefined.Registration.v1"] =
            ComplianceCoreJsonContext.Default.TrainingRequirementRegistration,
    };

    /// <summary>Registered schema names.</summary>
    public static IReadOnlyCollection<string> Schemas => Entries.Keys;

    /// <summary>Looks up the serializer metadata registered for a schema.</summary>
    public static bool TryGet(string schema, [NotNullWhen(true)] out JsonTypeInfo? info)
    {
        ArgumentNullException.ThrowIfNull(schema);
        return Entries.TryGetValue(schema, out info);
    }
}
