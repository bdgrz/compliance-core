using System.Text.Json;
using System.Text.Json.Serialization;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Projections;
using Badger.Features.AccessControl.Queries;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessReviews.Commands;
using Badger.Features.AccessReviews.Events;
using Badger.Features.AccessReviews.Models;
using Badger.Features.AccessReviews.Queries;
using Badger.Features.AdvisorCollaboration.Commands;
using Badger.Features.AdvisorCollaboration.Events;
using Badger.Features.AdvisorCollaboration.Models;
using Badger.Features.AdvisorCollaboration.Projections;
using Badger.Features.AdvisorCollaboration.Queries;
using Badger.Features.Applications.Commands;
using Badger.Features.Applications.Events;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Queries;
using Badger.Features.Applications.Rules;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.AttestRecords.Events;
using Badger.Features.AttestRecords.Models;
using Badger.Features.AttestRecords.Queries;
using Badger.Features.AuditorRequests.Commands;
using Badger.Features.AuditorRequests.Events;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Queries;
using Badger.Features.AuditPackages.Commands;
using Badger.Features.AuditPackages.Events;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Queries;
using Badger.Features.AuditPopulations.Commands;
using Badger.Features.AuditPopulations.Events;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditPopulations.Queries;
using Badger.Features.Boundaries.Commands;
using Badger.Features.Boundaries.Contracts;
using Badger.Features.Boundaries.Events;
using Badger.Features.Boundaries.Models;
using Badger.Features.Boundaries.Queries;
using Badger.Features.Changes.Commands;
using Badger.Features.Changes.Events;
using Badger.Features.Changes.Models;
using Badger.Features.Changes.Queries;
using Badger.Features.Commitments.Commands;
using Badger.Features.Commitments.Contracts;
using Badger.Features.Commitments.Events;
using Badger.Features.Commitments.Models;
using Badger.Features.Commitments.Queries;
using Badger.Features.Content.Models;
using Badger.Features.ControlMappings.Commands;
using Badger.Features.ControlMappings.Events;
using Badger.Features.ControlMappings.Models;
using Badger.Features.ControlMappings.Queries;
using Badger.Features.Controls.Commands;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Events;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Queries;
using Badger.Features.Criteria.Commands;
using Badger.Features.Criteria.Events;
using Badger.Features.Criteria.Models;
using Badger.Features.Criteria.Queries;
using Badger.Features.Evaluations.Commands;
using Badger.Features.Evaluations.Events;
using Badger.Features.Evaluations.Models;
using Badger.Features.Evaluations.Queries;
using Badger.Features.Evidence.Commands;
using Badger.Features.Evidence.Events;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Queries;
using Badger.Features.Examinations.Commands;
using Badger.Features.Examinations.Events;
using Badger.Features.Examinations.History;
using Badger.Features.Examinations.Models;
using Badger.Features.Examinations.Queries;
using Badger.Features.Examinations.Rules;
using Badger.Features.Exports.Commands;
using Badger.Features.Exports.Events;
using Badger.Features.Exports.Models;
using Badger.Features.FirmPortfolio.Models;
using Badger.Features.FirmPortfolio.Queries;
using Badger.Features.Incidents.Commands;
using Badger.Features.Incidents.Events;
using Badger.Features.Incidents.Models;
using Badger.Features.Incidents.Queries;
using Badger.Features.MethodologyTemplates.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.MethodologyTemplates.Models;
using Badger.Features.MethodologyTemplates.Queries;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Commands;
using Badger.Features.Operations.Events;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Queries;
using Badger.Features.Policies.Commands;
using Badger.Features.Policies.Contracts;
using Badger.Features.Policies.Events;
using Badger.Features.Policies.Models;
using Badger.Features.Policies.Queries;
using Badger.Features.Policies.Rules;
using Badger.Features.PolicyDistribution.Commands;
using Badger.Features.PolicyDistribution.Events;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.PolicyDistribution.Rules;
using Badger.Features.Processes.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Commands;
using Badger.Features.Programs.Events;
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Commands;
using Badger.Features.Providers.Events;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Queries;
using Badger.Features.Readiness.Commands;
using Badger.Features.Readiness.Events;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Projections;
using Badger.Features.Readiness.Queries;
using Badger.Features.Remediation.Commands;
using Badger.Features.Remediation.Events;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Queries;
using Badger.Features.Responsibilities.Commands;
using Badger.Features.Responsibilities.Events;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Responsibilities.Queries;
using Badger.Features.Retention.Commands;
using Badger.Features.Retention.Events;
using Badger.Features.Retention.Models;
using Badger.Features.Retention.Queries;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Events;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Queries;
using Badger.Features.Snapshots.Commands;
using Badger.Features.Snapshots.Events;
using Badger.Features.Snapshots.Models;
using Badger.Features.Snapshots.Queries;
using Badger.Features.SourceFacts.Projections;
using Badger.Features.SourceUse.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Commands;
using Badger.Features.SystemDescription.Events;
using Badger.Features.SystemDescription.Models;
using Badger.Features.SystemDescription.Processes;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.SystemDescription.Queries;
using Badger.Features.TechnologyInventory.Commands;
using Badger.Features.TechnologyInventory.Events;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.TechnologyInventory.Queries;
using Badger.Features.Tenants.Commands;
using Badger.Features.Tenants.Events;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Queries;
using Badger.Features.UserIdentities.Commands;
using Badger.Features.UserIdentities.Events;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Queries;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Events;
using Badger.Features.Work.Models;
using Badger.Features.Work.Projections;
using Badger.Features.Work.Queries;
using Badger.Features.Work.Rules;
using Badger.Features.Workforce.Commands;
using Badger.Features.Workforce.Events;
using Badger.Features.Workforce.Models;
using Badger.Features.Workforce.Projections;
using Badger.Features.Workforce.Queries;
using Cntryl.Portia;
namespace Badger;

[JsonSourceGenerationOptions(
    JsonSerializerDefaults.Web,
    PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(Badger.Features.Evidence.Events.EvidenceSupportWithdrawn))]
[JsonSerializable(typeof(Badger.Features.Evidence.Commands.WithdrawEvidenceSupport))]
[JsonSerializable(typeof(Badger.Features.Evidence.Models.EvidenceSupportStatusView))]
[JsonSerializable(typeof(Badger.Features.Evidence.Models.EvidenceSupportWithdrawalView))]
[JsonSerializable(typeof(Page<Badger.Features.Evidence.Models.EvidenceSupportStatusView>))]
[JsonSerializable(typeof(Badger.Features.Readiness.Commands.RunDailyReadinessAssessments))]
[JsonSerializable(typeof(FindingClosureProposed))]
[JsonSerializable(typeof(ProposeFindingClosure))]
[JsonSerializable(typeof(ReviewFindingClosure))]
[JsonSerializable(typeof(WithdrawFindingClosure))]
[JsonSerializable(typeof(ReviseFindingAnalysis))]
[JsonSerializable(typeof(FindingClosureReturned))]
[JsonSerializable(typeof(FindingClosureWithdrawn))]
[JsonSerializable(typeof(FindingAnalysisRevised))]
[JsonSerializable(typeof(PlatformOperatorStateView))]
[JsonSerializable(typeof(DesignatePlatformPrimary))]
[JsonSerializable(typeof(ReleasePlatformPrimary))]
[JsonSerializable(typeof(Page<Badger.Features.Tenants.Models.PlatformOperatorDirectoryEntry>))]
[JsonSerializable(typeof(Badger.Features.Tenants.Projections.PlatformOperatorDirectoryRow))]
[JsonSerializable(typeof(Badger.Features.AccessControl.Events.PlatformOperatorBootstrapCompleted))]
[JsonSerializable(typeof(Badger.Features.AccessControl.Events.PlatformOperatorAccessGranted))]
[JsonSerializable(typeof(Badger.Features.AccessControl.Events.PlatformOperatorBootstrapAccessGranted))]
[JsonSerializable(typeof(Badger.Features.AccessControl.Processes.ReconcilePlatformPrimarySignal))]
[JsonSerializable(typeof(Badger.Features.AccessControl.Events.PlatformOperatorAccessRevoked))]
[JsonSerializable(typeof(Badger.Features.AccessControl.Events.PlatformOperatorBootstrapGrantAndMarkAccepted))]
[JsonSerializable(typeof(Badger.Features.AccessControl.Events.PlatformOperatorPrimaryMarkAccepted))]
[JsonSerializable(typeof(Badger.Features.AccessControl.Events.PlatformOperatorPrimaryMarkFenced))]
[JsonSerializable(typeof(Badger.Features.AccessControl.Events.PlatformOperatorPrimaryUnmarked))]
[JsonSerializable(typeof(Badger.Features.AccessControl.Events.PrimaryPlatformOperatorSeatReserved))]
[JsonSerializable(typeof(Badger.Features.AccessControl.Events.PrimaryPlatformOperatorAppointed))]
[JsonSerializable(typeof(Badger.Features.AccessControl.Events.PrimaryPlatformOperatorSeatRefused))]
[JsonSerializable(typeof(Badger.Features.AccessControl.Events.PrimaryPlatformOperatorSeatReleased))]
[JsonSerializable(typeof(Badger.Features.AccessControl.Events.PrimaryPlatformOperatorSeatVacated))]
[JsonSerializable(typeof(Badger.Features.AccessControl.Events.AccessPolicyActivated))]
[JsonSerializable(typeof(DesignatePrimaryOrgAdmin))]
[JsonSerializable(typeof(ReleasePrimaryOrgAdmin))]
[JsonSerializable(typeof(MarkMemberPrimary))]
[JsonSerializable(typeof(UnmarkMemberPrimary))]
[JsonSerializable(typeof(RecordPrimaryMarkOutcome))]
[JsonSerializable(typeof(PrimaryOrgAdminsView))]
[JsonSerializable(typeof(PrimaryOrgAdminSeat))]
[JsonSerializable(typeof(PrimaryOrgAdminDesignationRequested))]
[JsonSerializable(typeof(PrimaryOrgAdminDesignated))]
[JsonSerializable(typeof(PrimaryOrgAdminDesignationRefused))]
[JsonSerializable(typeof(PrimaryOrgAdminReleased))]
[JsonSerializable(typeof(MemberMarkedPrimary))]
[JsonSerializable(typeof(MemberPrimaryMarkRefused))]
[JsonSerializable(typeof(MemberPrimaryMarkRemoved))]
[JsonSerializable(typeof(Badger.Features.AccessControl.Models.AccessAdmissionEvidence))]
[JsonSerializable(typeof(Badger.Features.AccessControl.Models.AccessAdmissionSourceVersion))]
[JsonSerializable(typeof(Badger.Features.Criteria.Commands.AbandonCriteriaEditionDraft))]
[JsonSerializable(typeof(Badger.Features.Criteria.Commands.BeginCriteriaEditionRename))]
[JsonSerializable(typeof(Badger.Features.Criteria.Commands.BeginCriteriaPublication))]
[JsonSerializable(typeof(Badger.Features.Criteria.Commands.CancelCriteriaEditionDraftRequest))]
[JsonSerializable(typeof(Badger.Features.Criteria.Commands.CancelCriteriaEditionRename))]
[JsonSerializable(typeof(Badger.Features.Criteria.Commands.ChooseInitialEditionLabel))]
[JsonSerializable(typeof(Badger.Features.Criteria.Commands.CorrectCriterionSummary))]
[JsonSerializable(typeof(Badger.Features.Criteria.Commands.DraftCriteriaEdition))]
[JsonSerializable(typeof(Badger.Features.Criteria.Commands.SetCriteriaEditionField))]
[JsonSerializable(typeof(Badger.Features.Criteria.Commands.SetCriteriaEditionDisclosure))]
[JsonSerializable(typeof(Badger.Features.Criteria.Commands.ProposeCriterionChange))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriteriaEditionDraftAbandoned))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriteriaEditionDraftActivated))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriteriaEditionDraftRenamed))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriteriaEditionDraftRequestCancelled))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriteriaEditionDraftRequested))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriteriaEditionDrafted))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriteriaEditionOperationAttemptFenced))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriteriaEditionPublished))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriteriaEditionValueOperationClaimed))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriteriaEditionValueProposed))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriteriaEditionValueAccepted))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriteriaEditionValueRefused))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriteriaEditionRenameCancelled))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriteriaEditionRenameCompleted))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriteriaEditionRenameRefused))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriteriaEditionRenameRequested))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriteriaInitialLabelRefused))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriteriaInitialLabelRequested))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriteriaPublicationAbortCleanupCompleted))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriteriaPublicationAborted))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriteriaPublicationStarted))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriteriaSeedDisclosureRecorded))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriteriaSeedImportCompleted))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriteriaSeedMetadataRecorded))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriterionChangeProposed))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriterionEntryOperationClaimed))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriterionEntryOperationSeedClaimed))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriterionSeedProposed))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriterionChangeRefused))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriterionChanged))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriterionOperationAttemptFenced))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriterionSummaryCorrected))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriterionSummaryUnchanged))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriterionSummaryRefused))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriterionSummaryAttemptFenced))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriterionWitnessPinFenced))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriterionWitnessPinned))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.CriterionWitnessRefused))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.EditionLabelConfirmed))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.EditionLabelReleased))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.EditionLabelReserved))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.EditionLabelReservationFenced))]
[JsonSerializable(typeof(Badger.Features.Criteria.Events.EditionLabelReservationRefused))]
[JsonSerializable(typeof(Badger.Features.Criteria.Models.CriteriaEditionDraftView))]
[JsonSerializable(typeof(Badger.Features.Criteria.Models.CriteriaEditionValueIntent))]
[JsonSerializable(typeof(Badger.Features.Criteria.Models.CriteriaEditionValueDecisionEvidence))]
[JsonSerializable(typeof(Badger.Features.Criteria.Models.CriteriaEntryDecisionEvidence))]
[JsonSerializable(typeof(Badger.Features.Criteria.Models.CriteriaEntryAuthorityResult))]
[JsonSerializable(typeof(Badger.Features.Criteria.Models.CriteriaEntryAuthorityStatus))]
[JsonSerializable(typeof(Badger.Features.Criteria.Models.CriteriaEntryProof))]
[JsonSerializable(typeof(Badger.Features.Criteria.Models.CriteriaOperationReceipt))]
[JsonSerializable(typeof(Badger.Features.Criteria.Models.CriterionChangeIntent))]
[JsonSerializable(typeof(Badger.Features.Criteria.Models.CriterionSummaryIntent))]
[JsonSerializable(typeof(Badger.Features.Criteria.Models.RuntimeCriteriaDisclosure))]
[JsonSerializable(typeof(Badger.Features.Criteria.Models.RuntimeCriteriaDisclosurePage))]
[JsonSerializable(typeof(Badger.Features.Criteria.Models.RuntimeCriteriaEdition))]
[JsonSerializable(typeof(Badger.Features.Criteria.Models.RuntimeCriteriaEditionsPage))]
[JsonSerializable(typeof(Badger.Features.Criteria.Models.RuntimeCriteriaEntry))]
[JsonSerializable(typeof(Badger.Features.Criteria.Models.RuntimeCriteriaPage))]
[JsonSerializable(typeof(Badger.Features.Criteria.Commands.ApplyCriteriaLabelConfirmation))]
[JsonSerializable(typeof(Badger.Features.Criteria.Commands.ApplyCriteriaEditionLabelRefusal))]
[JsonSerializable(typeof(Badger.Features.Criteria.Commands.DecideCriteriaEditionLabelRefusal))]
[JsonSerializable(typeof(Badger.Features.Criteria.Commands.ApplyCriteriaLabelReservation))]
[JsonSerializable(typeof(Badger.Features.Criteria.Commands.CompleteCriteriaPublicationAbort))]
[JsonSerializable(typeof(Badger.Features.Criteria.Commands.CompleteCriteriaPublication))]
[JsonSerializable(typeof(Badger.Features.Criteria.Commands.DecideCriteriaWitnessRefusal))]
[JsonSerializable(typeof(Badger.Features.Criteria.Commands.AbortCriteriaPublication))]
[JsonSerializable(typeof(Badger.Features.Criteria.Commands.ConfirmCriteriaEditionLabel))]
[JsonSerializable(typeof(Badger.Features.Criteria.Commands.FenceCriteriaPublicationWitness))]
[JsonSerializable(typeof(Badger.Features.Criteria.Commands.FenceCriteriaEditionLabelRequest))]
[JsonSerializable(typeof(Badger.Features.Criteria.Commands.PinCriteriaPublicationWitness))]
[JsonSerializable(typeof(Badger.Features.Criteria.Commands.ReleaseCriteriaEditionLabel))]
[JsonSerializable(typeof(Badger.Features.Criteria.Commands.ReserveCriteriaEditionLabel))]
[JsonSerializable(typeof(Badger.Features.Criteria.Processes.ReconcileCriteriaLabelSignal))]
[JsonSerializable(typeof(Badger.Features.Criteria.Processes.ReconcileCriteriaValueSignal))]
[JsonSerializable(typeof(Badger.Features.Criteria.Processes.ReconcileCriteriaPublicationSignal))]
[JsonSerializable(typeof(Badger.Features.Criteria.Processes.ReconcileCriteriaEntrySignal))]
[JsonSerializable(typeof(Badger.Features.Programs.Events.ProgramCreationAttemptFenced))]
[JsonSerializable(typeof(Badger.Features.Programs.Models.CriteriaPublicationProof))]
[JsonSerializable(typeof(Badger.Features.Criteria.Models.RuntimeCriteriaDisclosureIndexRow))]
[JsonSerializable(typeof(Badger.Features.Criteria.Models.RuntimeCriteriaEditionIndexRow))]
[JsonSerializable(typeof(Badger.Features.Criteria.Models.RuntimeCriteriaEntryIndexRow))]
[JsonSerializable(typeof(Badger.Features.Criteria.Models.RuntimeCriteriaPendingIndex))]
[JsonSerializable(typeof(Badger.Features.Criteria.Models.RuntimeCriteriaProjectionClock))]
[JsonSerializable(typeof(Badger.Features.Criteria.Models.RuntimeCriteriaEditionFactIndexRow))]
[JsonSerializable(typeof(Badger.Features.Criteria.Models.RuntimeCriteriaValueClaimIndexRow))]
[JsonSerializable(typeof(Badger.Features.Criteria.Models.RuntimeCriteriaValuePendingIndexRow))]
[JsonSerializable(typeof(Badger.Features.Criteria.Models.RuntimeCriteriaValueUnresolvedIndexRow))]
[JsonSerializable(typeof(Badger.Features.Commitments.Governance.Commands.ConfirmCommitmentControlLink))]
[JsonSerializable(typeof(Badger.Features.Commitments.Governance.Commands.DiscardCommitmentDraft))]
[JsonSerializable(typeof(Badger.Features.Commitments.Governance.Commands.DraftCommitment))]
[JsonSerializable(typeof(Badger.Features.Commitments.Governance.Commands.LinkCommitmentToControl))]
[JsonSerializable(typeof(Badger.Features.Commitments.Governance.Commands.ProposeCommitmentChange))]
[JsonSerializable(typeof(Badger.Features.Commitments.Governance.Commands.RetireGovernanceCommitment))]
[JsonSerializable(typeof(Badger.Features.Commitments.Governance.Commands.ReviewGovernanceCommitmentDraft))]
[JsonSerializable(typeof(Badger.Features.Commitments.Governance.Commands.ReviseGovernanceCommitmentDraft))]
[JsonSerializable(typeof(Badger.Features.Commitments.Governance.Commands.UnlinkCommitmentFromControl))]
[JsonSerializable(typeof(Badger.Features.Commitments.Governance.Events.CommitmentChangeProposed))]
[JsonSerializable(typeof(Badger.Features.Commitments.Governance.Events.CommitmentChangesRequested))]
[JsonSerializable(typeof(Badger.Features.Commitments.Governance.Events.CommitmentControlLinkConfirmed))]
[JsonSerializable(typeof(Badger.Features.Commitments.Governance.Events.CommitmentControlLinked))]
[JsonSerializable(typeof(Badger.Features.Commitments.Governance.Events.CommitmentControlUnlinked))]
[JsonSerializable(typeof(Badger.Features.Commitments.Governance.Events.CommitmentDraftDiscarded))]
[JsonSerializable(typeof(Badger.Features.Commitments.Governance.Events.CommitmentDrafted))]
[JsonSerializable(typeof(Badger.Features.Commitments.Governance.Events.CommitmentVersionApproved))]
[JsonSerializable(typeof(Badger.Features.Commitments.Governance.Events.GovernanceCommitmentDraftRevised))]
[JsonSerializable(typeof(Badger.Features.Commitments.Governance.Events.GovernanceCommitmentRetired))]
[JsonSerializable(typeof(Badger.Features.Commitments.Governance.Models.ApprovedCommitment))]
[JsonSerializable(typeof(Badger.Features.Commitments.Governance.Models.CommitmentLinkStatus))]
[JsonSerializable(typeof(Badger.Features.Commitments.Governance.Models.CommitmentSourceCitation))]
[JsonSerializable(typeof(Badger.Features.Commitments.Governance.Models.CommitmentStatus))]
[JsonSerializable(typeof(Badger.Features.Commitments.Governance.Models.CommitmentTerms))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Commands.DesignatePartner))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Commands.DraftIndependenceRuleSet))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Commands.RatifyIndependenceRuleSet))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Commands.RecordFirmNonattestService))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Commands.ReviseIndependenceRuleSetDraft))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Commands.ReviseNonattestService))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Commands.RevokePartnerDesignation))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Commands.VoidNonattestService))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Events.FirmNonattestServiceRecorded))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Events.IndependenceRuleSetDraftRevised))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Events.IndependenceRuleSetDrafted))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Events.IndependenceRuleSetRatified))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Events.NonattestServiceRevised))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Events.NonattestServiceVoided))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Events.PartnerDesignated))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Events.PartnerDesignationRevoked))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Models.FirmServiceReceipt))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Models.IndependenceAssessmentView))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Models.IndependenceRuleSetTerms))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Models.IndependenceRuleSetView))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Models.NonattestServiceClassification))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Models.NonattestServiceRecordView))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Models.NonattestServiceTerms))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Models.NonattestServiceVersion))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Models.PartnerDesignationView))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Queries.GetActiveIndependenceRuleSet))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Queries.GetNonattestServiceRecord))]
[JsonSerializable(typeof(Badger.Features.FirmServices.Queries.GetNonattestServiceRecordRevision))]
[JsonSerializable(typeof(Badger.Features.AccessControl.Events.MemberPersonLinkAdmissionCancelled))]
[JsonSerializable(typeof(Badger.Features.AccessControl.Events.MemberPersonLinkAdmitted))]
[JsonSerializable(typeof(Badger.Features.AccessControl.Events.MemberPersonLinkConfirmed))]
[JsonSerializable(typeof(Badger.Features.AccessControl.Events.MemberPersonLinkRefused))]
[JsonSerializable(typeof(Badger.Features.AccessControl.Events.MemberPersonLinkReleased))]
[JsonSerializable(typeof(Badger.Features.Boundaries.Events.BoundaryChangesRequested))]
[JsonSerializable(typeof(Badger.Features.Boundaries.Events.BoundaryDrafted))]
[JsonSerializable(typeof(Badger.Features.Boundaries.Events.BoundaryVersionApproved))]
[JsonSerializable(typeof(Badger.Features.Evidence.Events.ArtifactHandlingClassChanged))]
[JsonSerializable(typeof(Badger.Features.Evidence.Events.EvidenceRedactionRejected))]
[JsonSerializable(typeof(Badger.Features.Examinations.Events.ExaminationAuditorChanged))]
[JsonSerializable(typeof(Badger.Features.Examinations.Events.ExaminationClosed))]
[JsonSerializable(typeof(Badger.Features.Examinations.Events.ExaminationDatesConfirmed))]
[JsonSerializable(typeof(Badger.Features.Examinations.Events.ExaminationOpened))]
[JsonSerializable(typeof(Badger.Features.Examinations.Events.ExaminationSignersNamed))]
[JsonSerializable(typeof(Badger.Features.Examinations.Events.ExaminationTargetDatesSet))]
[JsonSerializable(typeof(Badger.Features.Examinations.Events.ManagementAssertionSigned))]
[JsonSerializable(typeof(Badger.Features.MethodologyTemplates.Events.MethodologyTemplateAppliedV4))]
[JsonSerializable(typeof(Badger.Features.MethodologyTemplates.Events.MethodologyTemplateCreationRefused))]
[JsonSerializable(typeof(Badger.Features.MethodologyTemplates.Events.MethodologyTemplateNameClaimed))]
[JsonSerializable(typeof(Badger.Features.MethodologyTemplates.Events.TemplateApplicationCompleted))]
[JsonSerializable(typeof(Badger.Features.MethodologyTemplates.Events.TemplateEntryProposalPrepared))]
[JsonSerializable(typeof(Badger.Features.Operations.Events.ControlOccurrenceCancelled))]
[JsonSerializable(typeof(Badger.Features.PolicyDistribution.Events.AcknowledgementWordingSet))]
[JsonSerializable(typeof(Badger.Features.PolicyDistribution.Events.PolicyCampaignWorkforceAudienceAmended))]
[JsonSerializable(typeof(Badger.Features.Programs.Events.ProgramRenamed))]
[JsonSerializable(typeof(Badger.Features.Programs.Events.ProgramStageChanged))]
[JsonSerializable(typeof(Badger.Features.Programs.Events.ProgramTargetsRevised))]
[JsonSerializable(typeof(Badger.Features.Readiness.Events.ReadinessAssessmentRecordedV2))]
[JsonSerializable(typeof(Badger.Features.Readiness.Events.TypeIEntryDecided))]
[JsonSerializable(typeof(Badger.Features.Risks.Events.RiskReassessmentTriggerRaised))]
[JsonSerializable(typeof(Badger.Features.Risks.Events.RiskReassessmentTriggerTriaged))]
[JsonSerializable(typeof(Badger.Features.TechnologyInventory.Events.InformationAssetClassified))]
[JsonSerializable(typeof(Badger.Features.TechnologyInventory.Events.InformationAssetDetailsChanged))]
[JsonSerializable(typeof(Badger.Features.TechnologyInventory.Events.InformationAssetOwnerChanged))]
[JsonSerializable(typeof(Badger.Features.TechnologyInventory.Events.InformationAssetRecorded))]
[JsonSerializable(typeof(Badger.Features.TechnologyInventory.Events.InformationAssetRetired))]
[JsonSerializable(typeof(Badger.Features.Work.Events.WeeklyWorkDigestSent))]
[JsonSerializable(typeof(Badger.Features.Work.Events.WeeklyWorkDigestSkipped))]
[JsonSerializable(typeof(Badger.Features.Work.Events.WorkItemAutomaticallyEscalated))]
[JsonSerializable(typeof(Badger.Features.Workforce.Events.PersonLinkedToMember))]
[JsonSerializable(typeof(Badger.Features.Workforce.Events.PersonMemberLinkRefused))]
[JsonSerializable(typeof(Badger.Features.Workforce.Events.PersonUnlinkedFromMember))]
[JsonSerializable(typeof(Badger.Features.Readiness.Models.ReadinessComputedGapFingerprint))]
[JsonSerializable(typeof(Badger.Features.MethodologyTemplates.Models.MethodologyTemplateCreationIntent))]
[JsonSerializable(typeof(Badger.Features.Examinations.Commands.OpenExamination))]
[JsonSerializable(typeof(Badger.Features.Evidence.Commands.ChangeArtifactHandlingClass))]
[JsonSerializable(typeof(Badger.Features.Readiness.Commands.DecideTypeIEntryV3))]
[JsonSerializable(typeof(Badger.Features.Risks.Commands.RaiseRiskReassessmentTrigger))]
[JsonSerializable(typeof(Badger.Features.Workforce.Commands.LinkPersonToMember))]
[JsonSerializable(typeof(Badger.Features.PolicyDistribution.Commands.SetAcknowledgementWording))]
[JsonSerializable(typeof(Badger.Features.Readiness.Commands.RecordReadinessAssessment))]
[JsonSerializable(typeof(Badger.Features.TechnologyInventory.Commands.ClassifyInformationAsset))]
[JsonSerializable(typeof(Badger.Features.Boundaries.Commands.DraftBoundary))]
[JsonSerializable(typeof(Badger.Features.Boundaries.Commands.ReviewBoundaryDraft))]
[JsonSerializable(typeof(Badger.Features.Evidence.Commands.ReviewEvidenceRedaction))]
[JsonSerializable(typeof(Badger.Features.Examinations.Commands.ChangeExaminationAuditor))]
[JsonSerializable(typeof(Badger.Features.Examinations.Commands.CloseExamination))]
[JsonSerializable(typeof(Badger.Features.Examinations.Commands.ConfirmExaminationDates))]
[JsonSerializable(typeof(Badger.Features.Examinations.Commands.NameExaminationSigners))]
[JsonSerializable(typeof(Badger.Features.Examinations.Commands.SetExaminationTargetDates))]
[JsonSerializable(typeof(Badger.Features.Examinations.Commands.SignManagementAssertion))]
[JsonSerializable(typeof(Badger.Features.MethodologyTemplates.Commands.ApplyMethodologyTemplateEntry))]
[JsonSerializable(typeof(Badger.Features.MethodologyTemplates.Commands.ApplyMethodologyTemplateV4))]
[JsonSerializable(typeof(Badger.Features.MethodologyTemplates.Commands.CreateMethodologyTemplateLine))]
[JsonSerializable(typeof(Badger.Features.MethodologyTemplates.Commands.CreateMethodologyTemplateV3))]
[JsonSerializable(typeof(Badger.Features.MethodologyTemplates.Commands.OpenTemplateVersionApplicationV4))]
[JsonSerializable(typeof(Badger.Features.MethodologyTemplates.Commands.RecordTemplateApplicationCompleted))]
[JsonSerializable(typeof(Badger.Features.MethodologyTemplates.Commands.RefuseMethodologyTemplateCreation))]
[JsonSerializable(typeof(Badger.Features.MethodologyTemplates.Commands.RetireMethodologyTemplateV3))]
[JsonSerializable(typeof(Badger.Features.Operations.Commands.CancelControlOccurrence))]
[JsonSerializable(typeof(Badger.Features.Operations.Commands.CancelRetiredControlOccurrence))]
[JsonSerializable(typeof(Badger.Features.PolicyDistribution.Commands.ApplyCampaignWorkforceChange))]
[JsonSerializable(typeof(Badger.Features.Programs.Commands.ChangeProgramStage))]
[JsonSerializable(typeof(Badger.Features.Programs.Commands.CreateProgramV3))]
[JsonSerializable(typeof(Badger.Features.Programs.Commands.RenameProgram))]
[JsonSerializable(typeof(Badger.Features.Programs.Commands.ReviseProgramTargets))]
[JsonSerializable(typeof(Badger.Features.Risks.Commands.TriageRiskReassessmentTrigger))]
[JsonSerializable(typeof(Badger.Features.TechnologyInventory.Commands.ChangeInformationAssetDetails))]
[JsonSerializable(typeof(Badger.Features.TechnologyInventory.Commands.ChangeInformationAssetOwner))]
[JsonSerializable(typeof(Badger.Features.TechnologyInventory.Commands.RetireInformationAsset))]
[JsonSerializable(typeof(Badger.Features.Workforce.Commands.ApplyPersonMemberLink))]
[JsonSerializable(typeof(Badger.Features.Workforce.Commands.ConcludeMemberPersonLink))]
[JsonSerializable(typeof(Badger.Features.Workforce.Commands.UnlinkPersonFromMember))]
[JsonSerializable(typeof(Badger.Features.Examinations.Models.ExaminationClosure))]
[JsonSerializable(typeof(Badger.Features.MethodologyTemplates.Models.MethodologyTemplateCreationConflictProofs))]
[JsonSerializable(typeof(Badger.Features.MethodologyTemplates.Models.MethodologyTemplateLegacyCreationConflictProofs))]
sealed partial class ComplianceCoreAdditionalJsonContext : JsonSerializerContext;
