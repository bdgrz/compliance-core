using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.AuditPackages.Models;
using Bdgrz.Compliance.Features.AuditPopulations.Models;
using Bdgrz.Compliance.Features.AuditPopulations.Rules;
using Bdgrz.Compliance.Features.Changes.Models;
using Bdgrz.Compliance.Features.Examinations.Models;
using Bdgrz.Compliance.Features.Exports.Models;
using Bdgrz.Compliance.Features.Incidents.Models;
using Bdgrz.Compliance.Features.Incidents.Rules;
using Bdgrz.Compliance.Features.MethodologyTemplates.Models;
using Bdgrz.Compliance.Features.MethodologyTemplates.Rules;
using Bdgrz.Compliance.Features.Operations.Handlers;
using Bdgrz.Compliance.Features.Operations.Models;
using Bdgrz.Compliance.Features.Programs.Models;
using Bdgrz.Compliance.Features.Remediation.Models;

namespace Bdgrz.Compliance;

// These legacy digests and cursors use System.Text.Json's default (General) settings.
[JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(IEnumerable<string[]>))]
[JsonSerializable(typeof(JsonObject))]
[JsonSerializable(typeof(ApplicationRelationshipPaging.RelationshipCursorPayload))]
[JsonSerializable(typeof(FindingContentIdentityFactory.FindingSourceContent))]
[JsonSerializable(typeof(StartTypeIIObservationPeriodHandler.OpeningManifest))]
[JsonSerializable(typeof(TypeIIPlanContent))]
[JsonSerializable(typeof(ManagementRepresentationLetterContent))]
[JsonSerializable(typeof(ManagementAssertionContent))]
[JsonSerializable(typeof(ExaminationSignOffContent))]
[JsonSerializable(typeof(AuditOutcomeContent))]
[JsonSerializable(typeof(AuditPackageBuildOutput))]
[JsonSerializable(typeof(ProgramRolloverContent))]
[JsonSerializable(typeof(ProgramRolloverVersionView))]
[JsonSerializable(typeof(ProgramRolloverApprovalView))]
[JsonSerializable(typeof(MethodologyTemplateRecordContent))]
[JsonSerializable(typeof(MethodologyTemplateReviewView))]
[JsonSerializable(typeof(ContributionDigestProjection))]
[JsonSerializable(typeof(TypeIIPeriodCloseSnapshotContent))]
[JsonSerializable(typeof(TypeIIPeriodAmendmentView))]
[JsonSerializable(typeof(TypeIIPeriodCloseApprovalView))]
[JsonSerializable(typeof(TypeIIPeriodCloseSnapshotView))]
[JsonSerializable(typeof(ComplianceIncidentContent))]
[JsonSerializable(typeof(ComplianceIncidentImpactAssessmentView))]
[JsonSerializable(typeof(ComplianceIncidentSystemDescriptionDecisionView))]
[JsonSerializable(typeof(IncidentAssessmentDigestProjection))]
[JsonSerializable(typeof(SignificantChangeContent))]
[JsonSerializable(typeof(SignificantChangeImpactContent))]
[JsonSerializable(typeof(SignificantChangeImpactView))]
[JsonSerializable(typeof(SignificantChangeWorkLinkView))]
[JsonSerializable(typeof(SignificantChangeSystemDescriptionDecisionView))]
[JsonSerializable(typeof(SignificantChangeView))]
[JsonSerializable(typeof(AuditPopulationDefinitionContent))]
[JsonSerializable(typeof(AuditPopulationDefinitionVersionView))]
[JsonSerializable(typeof(AuditPopulationSourceSnapshotView))]
[JsonSerializable(typeof(AuditPopulationRowView))]
[JsonSerializable(typeof(AuditPopulationReconciliationView))]
[JsonSerializable(typeof(AuditPopulationVersionView))]
[JsonSerializable(typeof(AuditPopulationAmendmentView))]
[JsonSerializable(typeof(AuditPopulationExportView))]
[JsonSerializable(typeof(PopulationDigestProjection))]
[JsonSerializable(typeof(MethodologyTemplateContent))]
[JsonSerializable(typeof(MethodologyTemplateVersionView))]
[JsonSerializable(typeof(IReadOnlyList<MethodologyTemplateContributionAcceptanceReference>))]
[JsonSerializable(typeof(TemplateDigestProjection))]
[JsonSerializable(typeof(TemplateApplicationDraftView))]
[JsonSerializable(typeof(TemplateApplicationSuccessorProposalView))]
[JsonSerializable(typeof(TemplateApplicationSuccessorDecisionView))]
[JsonSerializable(typeof(TemplateApplicationDigestProjection))]
[JsonSerializable(typeof(ClientExportContent))]
[JsonSerializable(typeof(ClientExportBuildAttemptView))]
[JsonSerializable(typeof(ClientExportAttestDeliveryView))]
sealed partial class CompatibilityJsonContext : JsonSerializerContext
{
    internal static JsonTypeInfo<T> Get<T>() => (JsonTypeInfo<T>)(Default.GetTypeInfo(typeof(T)) ??
        throw new InvalidOperationException($"No compatibility JSON metadata is registered for {typeof(T)}."));
}
