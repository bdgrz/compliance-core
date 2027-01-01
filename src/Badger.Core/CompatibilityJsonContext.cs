using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditPopulations.Rules;
using Badger.Features.Changes.Models;
using Badger.Features.Examinations.Models;
using Badger.Features.Exports.Models;
using Badger.Features.Incidents.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.MethodologyTemplates.Models;
using Badger.Features.MethodologyTemplates.Rules;
using Badger.Features.Operations.Handlers;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Models;
using Badger.Features.Remediation.Models;

namespace Badger;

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
