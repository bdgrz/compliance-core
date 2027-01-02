using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceUse.Models;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessReviews.Events;
using Badger.Features.AuditorRequests.Events;
using Badger.Features.Evidence.Events;
using Badger.Features.PolicyDistribution.Events;
using Badger.Features.Providers.Events;
using Badger.Features.Readiness.Events;
using Badger.Features.Remediation.Events;
using Badger.Features.Risks.Events;
namespace Badger.Features.SourceUse.History;

/// <summary>The existing reducer registrations, expressed once for full transient stream validation.</summary>
static class SourceUseFactKinds
{
    public static (SourceUsePurpose Purpose, bool Granted)? Classify(DomainEvent fact) => fact switch
    {
        AccessReviewItemCampaignCompletionUseAuthorized => (SourceUsePurpose.CampaignCompletion, true),
        AccessReviewItemCampaignCompletionUseSettled => (SourceUsePurpose.CampaignCompletion, false),
        AccessReviewItemDecisionAuthorized => (SourceUsePurpose.BulkDecision, true),
        AccessReviewItemDecisionSettled => (SourceUsePurpose.BulkDecision, false),
        AuditorResponseRequestResolutionUseAuthorized => (SourceUsePurpose.RequestResolution, true),
        AuditorResponseRequestResolutionUseSettled => (SourceUsePurpose.RequestResolution, false),
        ClientServicePersonalDecisionUseAuthorized => (SourceUsePurpose.EngagementPersonalDecision, true),
        ClientServicePersonalDecisionUseSettled => (SourceUsePurpose.EngagementPersonalDecision, false),
        CorrectiveActionFindingClosureUseAuthorized => (SourceUsePurpose.FindingClosure, true),
        CorrectiveActionFindingClosureUseSettled => (SourceUsePurpose.FindingClosure, false),
        EngagementServiceEpochAuthorized => (SourceUsePurpose.EngagementAcceptance, true),
        EngagementServiceEpochSettled => (SourceUsePurpose.EngagementAcceptance, false),
        EvidenceRequestActionCompletionUseAuthorized => (SourceUsePurpose.ActionCompletionReview, true),
        EvidenceRequestActionCompletionUseSettled => (SourceUsePurpose.ActionCompletionReview, false),
        FirmProfessionalDutyDesignationEngagementUseAuthorized => (SourceUsePurpose.EngagementPersonalDecision, true),
        FirmProfessionalDutyDesignationEngagementUseSettled => (SourceUsePurpose.EngagementPersonalDecision, false),
        FirmStaffProfessionalDutyUseAuthorized => (SourceUsePurpose.ProfessionalDutyRecording, true),
        FirmStaffProfessionalDutyUseSettled => (SourceUsePurpose.ProfessionalDutyRecording, false),
        FirmStaffRecordEngagementUseAuthorized => (SourceUsePurpose.EngagementPersonalDecision, true),
        FirmStaffRecordEngagementUseSettled => (SourceUsePurpose.EngagementPersonalDecision, false),
        IndependenceRuleCatalogEngagementUseAuthorized => (SourceUsePurpose.EngagementPersonalDecision, true),
        IndependenceRuleCatalogEngagementUseSettled => (SourceUsePurpose.EngagementPersonalDecision, false),
        IndependenceRuleRatificationCatalogEngagementUseAuthorized => (SourceUsePurpose.EngagementPersonalDecision, true),
        IndependenceRuleRatificationCatalogEngagementUseSettled => (SourceUsePurpose.EngagementPersonalDecision, false),
        PolicyCampaignParticipantCampaignClosureUseAuthorized => (SourceUsePurpose.CampaignClosure, true),
        PolicyCampaignParticipantCampaignClosureUseSettled => (SourceUsePurpose.CampaignClosure, false),
        PracticeIndependenceReservationSettled => (SourceUsePurpose.ActualStaffAssignment, false),
        PracticeIndependenceReserved => (SourceUsePurpose.ActualStaffAssignment, true),
        ProviderAssuranceReportProviderReviewUseAuthorized => (SourceUsePurpose.ProviderReview, true),
        ProviderAssuranceReportProviderReviewUseSettled => (SourceUsePurpose.ProviderReview, false),
        ReadinessGapPlanReadinessDecisionUseAuthorized => (SourceUsePurpose.ReadinessDecision, true),
        ReadinessGapPlanReadinessDecisionUseSettled => (SourceUsePurpose.ReadinessDecision, false),
        RiskMethodDecisionUseAuthorized or RiskGovernanceDecisionUseAuthorized or RiskTreatmentDecisionUseAuthorized => (SourceUsePurpose.RiskDecision, true),
        RiskMethodDecisionUseSettled or RiskGovernanceDecisionUseSettled or RiskTreatmentDecisionUseSettled => (SourceUsePurpose.RiskDecision, false),
        _ => null,
    };
}
