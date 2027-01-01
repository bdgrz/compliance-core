using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Programs.Readers;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Work.Rules;
using Badger.Features.AccessReviews.Commands;
using Badger.Features.AdvisorCollaboration.Commands;
using Badger.Features.Boundaries.Commands;
using Badger.Features.Commitments.Commands;
using Badger.Features.ControlMappings.Commands;
using Badger.Features.Controls.Commands;
using Badger.Features.Evaluations.Commands;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Evidence.Commands;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Commands;
using Badger.Features.Policies.Commands;
using Badger.Features.PolicyDistribution.Commands;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Commands;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Commands;
namespace Badger.Features.Work.Services;

/// <summary>Resolves the source commands behind queue actions; their mutation metadata controls the wall.</summary>
static class WorkSourceManagement
{
    internal static readonly IReadOnlyDictionary<string, Type[]> SourceRequests = new Dictionary<string, Type[]>
    {
        [WorkSource.ControlOccurrence] = [typeof(OpenControlOccurrence), typeof(AttestControlOccurrence), typeof(CorrectControlAttestation)],
        [WorkSource.OccurrenceReview] = [typeof(ReviewControlOccurrence)],
        [WorkSource.CorrectiveAction] = [typeof(CompleteCorrectiveAction)],
        [WorkSource.EvidenceRequest] = [typeof(FulfilEvidenceRequest)],
        [WorkSource.RiskTreatmentAction] = [typeof(SubmitRiskTreatmentActionCompletion)],
        [WorkSource.RiskTreatmentActionReview] = [typeof(ReviewRiskTreatmentActionCompletion)],
        [WorkSource.RiskControlTreatmentReview] = [typeof(ReviewRiskControlTreatment)],
        [WorkSource.ControlEvaluationReview] = [typeof(ReviewControlEvaluation)],
        [WorkSource.ControlOperatingPlanApproval] = [typeof(ApproveControlOperatingPlan)],
        [WorkSource.ControlCriterionMappingReview] = [typeof(ReviewControlCriterionMapping)],
        [WorkSource.CriterionApplicabilityReview] = [typeof(ReviewCriterionApplicability)],
        [WorkSource.AccessReviewReview] = [typeof(RecordAccessDecision)],
        [WorkSource.AccessReviewRemediation] = [typeof(RecordAccessRemediationChange)],
        [WorkSource.AdvisorFeedback] = [typeof(RespondToAdvisorFeedback), typeof(ResolveAdvisorFeedback)],
        [FindingClosureWork.Kind] = [typeof(ReviewFindingClosure)],
        [ControlDecisionWork.DraftReview] = [typeof(ReviewControl)],
        [ControlDecisionWork.DraftApproval] = [typeof(ApproveControl)],
        [ControlDecisionWork.RetirementReview] = [typeof(ReviewControl)],
        [ControlDecisionWork.RetirementApproval] = [typeof(RetireControl)],
        [PolicyDecisionWork.DraftReview] = [typeof(ReviewPolicyDraft)],
        [PolicyDecisionWork.DraftApproval] = [typeof(ApprovePolicy)],
        [PolicyDecisionWork.RetirementReview] = [typeof(ReviewPolicyDraft)],
        [PolicyDecisionWork.RetirementApproval] = [typeof(ApprovePolicyRetirement)],
        [PolicyDecisionWork.PeriodicReview] = [typeof(ConfirmPolicyReview)],
        [BoundaryDecisionWork.Review] = [typeof(ReviewBoundary)],
        [BoundaryDecisionWork.Approval] = [typeof(ApproveBoundary)],
        [CommitmentDecisionWork.Review] = [typeof(ReviewCommitmentDraft)],
        [CommitmentDecisionWork.Approval] = [typeof(ApproveCommitmentDraft)],
        [RiskAcceptanceWork.Kind] = [typeof(AcceptRisk)],
        [PolicyCampaignWork.Acknowledgement] = [typeof(AcknowledgePolicy)],
        [PolicyCampaignWork.TrainingCompletion] = [typeof(RecordTrainingCompletion)]
    };

    internal static bool IsManagementMutation(WorkCandidate candidate) =>
        SourceRequests.TryGetValue(candidate.Kind, out var requests) &&
        requests.Any(typeof(IClientManagementMutationRequest).IsAssignableFrom);
}
