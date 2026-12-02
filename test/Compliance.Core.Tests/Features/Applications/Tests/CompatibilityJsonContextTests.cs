using System.Text.Json;
using System.Text.Json.Nodes;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.AuditPackages.Models;
using Bdgrz.Compliance.Features.AuditPopulations.Models;
using Bdgrz.Compliance.Features.AuditPopulations.Rules;
using Bdgrz.Compliance.Features.Changes.Models;
using Bdgrz.Compliance.Features.Examinations.Models;
using Bdgrz.Compliance.Features.Incidents.Models;
using Bdgrz.Compliance.Features.Incidents.Rules;
using Bdgrz.Compliance.Features.MethodologyTemplates.Models;
using Bdgrz.Compliance.Features.MethodologyTemplates.Rules;
using Bdgrz.Compliance.Features.Operations.Handlers;
using Bdgrz.Compliance.Features.Operations.Models;
using Bdgrz.Compliance.Features.Programs.Models;
using Bdgrz.Compliance.Features.Remediation.Models;
using Cntryl.Portia;

namespace Bdgrz.Compliance.Tests.Features.Applications.Tests;

public sealed class CompatibilityJsonContextTests
{
    [Fact]
    public void ShouldPreserveLegacyDigestBytesGivenTemplateApplicationHistory()
    {
        // Arrange
        var id = Uuid.Parse("00000001-1111-4111-8111-000000000001", System.Globalization.CultureInfo.InvariantCulture);
        var at = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var record = new MethodologyTemplateRecordContent("access", "control", "Access", "Summary", []);
        var content = new MethodologyTemplateContent("name", "description", "soc2", [record]);
        var version = new MethodologyTemplateVersionView(id, id, 1, "approved", content, "hash", id,
            "author", at, null, null, null, null, "initial");
        var draft = new TemplateApplicationDraftView("access", "control", id, "draft", null, null, null);
        var proposal = new TemplateApplicationSuccessorProposalView(version, "hash", "adopt", "author", id, at);
        var decision = new TemplateApplicationSuccessorDecisionView(id, 1, "adopt", "reason", id, "reviewer", at);
        var state = new TemplateApplicationView(id, id, id, "applied", 1, id, id, 1, "hash", "key", "digest",
            version, [draft], [proposal], [decision], true, id, "requester", at, id, "actor", at);
        var legacy = new
        {
            state.TenantId,
            state.ProgramId,
            state.TemplateApplicationId,
            state.Status,
            state.Revision,
            state.TemplateId,
            state.TemplateVersionId,
            state.TemplateVersionNumber,
            state.TemplateContentSha256,
            state.ApplicationKey,
            state.SourceVersion,
            state.Drafts,
            state.SuccessorProposals,
            state.SuccessorDecisions,
            state.IsActivated,
            state.RequestedByMemberId,
            state.RequestedByDisplay,
            state.RequestedAt,
            state.ActorMemberId,
            state.ActorDisplay,
            state.UpdatedAt,
        };

        // Act
        var projectionBytes = JsonSerializer.SerializeToUtf8Bytes(TemplateApplicationDigestProjection.From(state),
            CompatibilityJsonContext.Get<TemplateApplicationDigestProjection>());

        // Assert
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(legacy), projectionBytes);
        AssertLegacy(draft);
        AssertLegacy(proposal);
        AssertLegacy(decision);

        static void AssertLegacy<T>(T value) => Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(value),
            JsonSerializer.SerializeToUtf8Bytes(value, CompatibilityJsonContext.Get<T>()));
    }

    [Fact]
    public void ShouldPreserveLegacyDigestBytesGivenMethodologyTemplateHistory()
    {
        // Arrange
        var id = Uuid.Parse("00000001-1111-4111-8111-000000000001", System.Globalization.CultureInfo.InvariantCulture);
        var at = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var record = new MethodologyTemplateRecordContent("access", "control", "Access", "Summary", []);
        var content = new MethodologyTemplateContent("name", "description", "soc2", [record]);
        var review = new MethodologyTemplateReviewView(id, "approved", "reviewed", id, "reviewer", at);
        var version = new MethodologyTemplateVersionView(id, id, 1, "draft", content, "hash", id,
            "author", at, review, null, null, null, "initial");
        IReadOnlyList<MethodologyTemplateVersionView> versions = [version];
        IReadOnlyList<MethodologyTemplateContributionAcceptanceReference> contributions = [];
        const string status = "active";
        string? retirementRationale = null;
        DateOnly? retiredEffectiveOn = null;
        var templateId = id;
        var legacy = new { templateId, status, versions, retirementRationale, retiredEffectiveOn };
        var projection = new TemplateDigestProjection(id, status, versions, retirementRationale, retiredEffectiveOn);

        // Act
        var projectionBytes = JsonSerializer.SerializeToUtf8Bytes(projection, CompatibilityJsonContext.Get<TemplateDigestProjection>());

        // Assert
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(legacy), projectionBytes);
        AssertLegacy(content);
        AssertLegacy(record);
        AssertLegacy(version);
        AssertLegacy(review);
        AssertLegacy(contributions);

        static void AssertLegacy<T>(T value) => Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(value),
            JsonSerializer.SerializeToUtf8Bytes(value, CompatibilityJsonContext.Get<T>()));
    }

    [Fact]
    public void ShouldPreserveLegacyDigestBytesGivenAuditPopulationHistory()
    {
        // Arrange
        var id = Uuid.Parse("00000001-1111-4111-8111-000000000001", System.Globalization.CultureInfo.InvariantCulture);
        var at = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var day = new DateOnly(2026, 1, 2);
        var content = new AuditPopulationDefinitionContent("name", "purpose", "source", day, day.AddDays(1),
            "include", "exclude", "evidence", ["field"], [id]);
        var definition = new AuditPopulationDefinitionVersionView(1, content, "hash", id, "author", at, "reason");
        var source = new AuditPopulationSourceSnapshotView(id, 1, "source", "hash", 1, true, null, at, id, "author");
        var row = new AuditPopulationRowView(id, id, id, id, id, "row", "source", "included", "reason",
            new Dictionary<string, string> { ["field"] = "value" }, [], [id], id, "author", at);
        var reconciliation = new AuditPopulationReconciliationView("complete", 1, 1, 0, 0, 0, 0, 0, 0, 0, 0,
            [id], "reason", "hash", id, "author", at);
        var version = new AuditPopulationVersionView(1, 1, [source], [row], reconciliation, id, "close", "hash",
            true, id, "author", at, "reason");
        var amendment = new AuditPopulationAmendmentView(1, 2, "reason", [id], "hash", id, "author", at);
        var export = new AuditPopulationExportView(id, 1, "csv", "out.csv", "hash", id, at, id, "author");
        var projection = new PopulationDigestProjection(id, definition, id, "close", [source], [row], reconciliation);
        var legacy = new
        {
            AuditPopulationDefinitionId = id,
            Definition = definition,
            CloseSnapshotId = id,
            ContentSha256 = "close",
            SourceSnapshots = (IReadOnlyList<AuditPopulationSourceSnapshotView>)new[] { source },
            Rows = (IReadOnlyList<AuditPopulationRowView>)new[] { row },
            Reconciliation = reconciliation,
        };

        // Act
        var projectionBytes = JsonSerializer.SerializeToUtf8Bytes(projection, CompatibilityJsonContext.Get<PopulationDigestProjection>());

        // Assert
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(legacy), projectionBytes);
        AssertLegacy(content);
        AssertLegacy(definition);
        AssertLegacy(source);
        AssertLegacy(row);
        AssertLegacy(reconciliation);
        AssertLegacy(version);
        AssertLegacy(amendment);
        AssertLegacy(export);

        static void AssertLegacy<T>(T value) => Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(value),
            JsonSerializer.SerializeToUtf8Bytes(value, CompatibilityJsonContext.Get<T>()));
    }

    [Fact]
    public void ShouldPreserveLegacyDigestBytesGivenSignificantChangeHistory()
    {
        // Arrange
        var id = Uuid.Parse("00000001-1111-4111-8111-000000000001", System.Globalization.CultureInfo.InvariantCulture);
        var at = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var content = new SignificantChangeContent(null, null, null, "Title", "Description", new DateOnly(2026, 1, 2),
            null, id, [id], "high", "standard", [id]);
        var affected = new SignificantChangeAffectedRecordReference("control", id, id, 2);
        var impact = new SignificantChangeImpactContent("high", "reason", true, false, true, false,
            ["security"], [affected], [id], [id], [id], [id], true);
        var legacy = new
        {
            impact.Significance,
            impact.Rationale,
            impact.ChangesSystemBoundary,
            impact.ChangesServiceCommitment,
            impact.ChangesKeyControl,
            impact.ChangesInScopeInfrastructure,
            impact.ImpactDomains,
            impact.AffectedRecords,
            impact.RelatedReviewWorkIds,
            impact.RelatedCorrectiveActionIds,
            impact.RelatedExceptionIds,
            impact.EvidenceArtifactIds,
            impact.RequiresSystemDescriptionReview,
        };
        var assessment = new SignificantChangeImpactView(1, impact.Significance, impact.Rationale,
            impact.ChangesSystemBoundary, impact.ChangesServiceCommitment, impact.ChangesKeyControl,
            impact.ChangesInScopeInfrastructure, impact.ImpactDomains, impact.AffectedRecords,
            impact.RelatedReviewWorkIds, impact.RelatedCorrectiveActionIds, impact.RelatedExceptionIds,
            impact.EvidenceArtifactIds, impact.RequiresSystemDescriptionReview, "pending", id, "reviewer", at);
        var link = new SignificantChangeWorkLinkView(1, id, id, "actor", at);
        var decision = new SignificantChangeSystemDescriptionDecisionView(1, "review", id, "reason", id, "actor", at);
        var version = new SignificantChangeVersionView(1, content, "hash", id, "actor", at, "reason");
        var view = new SignificantChangeView(id, id, id, "active", 1, 1, version, [version], [assessment],
            [link], [decision], id, "actor", at);

        // Act
        var impactBytes = JsonSerializer.SerializeToUtf8Bytes(impact, CompatibilityJsonContext.Get<SignificantChangeImpactContent>());
        var contentBytes = JsonSerializer.SerializeToUtf8Bytes(content, CompatibilityJsonContext.Get<SignificantChangeContent>());
        var assessmentBytes = JsonSerializer.SerializeToUtf8Bytes(assessment, CompatibilityJsonContext.Get<SignificantChangeImpactView>());
        var linkBytes = JsonSerializer.SerializeToUtf8Bytes(link, CompatibilityJsonContext.Get<SignificantChangeWorkLinkView>());
        var decisionBytes = JsonSerializer.SerializeToUtf8Bytes(decision, CompatibilityJsonContext.Get<SignificantChangeSystemDescriptionDecisionView>());
        var viewBytes = JsonSerializer.SerializeToUtf8Bytes(view, CompatibilityJsonContext.Get<SignificantChangeView>());

        // Assert
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(legacy), impactBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(impact), impactBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(content), contentBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(assessment), assessmentBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(link), linkBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(decision), decisionBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(view), viewBytes);
    }

    [Fact]
    public void ShouldPreserveLegacyDigestBytesGivenIncidentAssessmentAndHistory()
    {
        // Arrange
        var id = Uuid.Parse("00000001-1111-4111-8111-000000000001", System.Globalization.CultureInfo.InvariantCulture);
        var at = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var content = new ComplianceIncidentContent(null, null, null, null, "Title", "Description", "security",
            "high", at, at, id, true, false, [id], "standard", [id]);
        var assessment = new ComplianceIncidentImpactAssessmentView(1, "high", "rationale", true, true,
            false, true, ["security"], [new("control", id, id, 2)], [id], [id], true, true, false,
            id, "reviewer", at);
        var decision = new ComplianceIncidentSystemDescriptionDecisionView(1, "review", id, "reason", id, "reviewer", at);
        var legacy = new
        {
            assessment.Significance,
            assessment.Rationale,
            assessment.ScopeImpactReviewed,
            assessment.ControlImpactReviewed,
            assessment.RiskImpactReviewed,
            assessment.VendorImpactReviewed,
            assessment.ImpactDomains,
            assessment.AffectedRecords,
            assessment.FollowUpWorkIds,
            assessment.EvidenceArtifactIds,
            assessment.RequiresSystemDescriptionReview,
            assessment.CustomerDataAffected,
            assessment.AvailabilitySlaAffected,
        };

        // Act
        var projectionBytes = JsonSerializer.SerializeToUtf8Bytes(IncidentAssessmentDigestProjection.From(assessment),
            CompatibilityJsonContext.Get<IncidentAssessmentDigestProjection>());
        var contentBytes = JsonSerializer.SerializeToUtf8Bytes(content, CompatibilityJsonContext.Get<ComplianceIncidentContent>());
        var assessmentBytes = JsonSerializer.SerializeToUtf8Bytes(assessment, CompatibilityJsonContext.Get<ComplianceIncidentImpactAssessmentView>());
        var decisionBytes = JsonSerializer.SerializeToUtf8Bytes(decision, CompatibilityJsonContext.Get<ComplianceIncidentSystemDescriptionDecisionView>());

        // Assert
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(legacy), projectionBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(content), contentBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(assessment), assessmentBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(decision), decisionBytes);
    }

    [Fact]
    public void ShouldPreserveLegacyDigestBytesGivenTypeIIPeriodHistory()
    {
        // Arrange
        var id = Uuid.Parse("00000001-1111-4111-8111-000000000001", System.Globalization.CultureInfo.InvariantCulture);
        var at = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var day = new DateOnly(2026, 1, 2);
        var source = new ExaminationContentReference("assessment", id, id, 2, "hash");
        var content = new TypeIIPeriodCloseSnapshotContent(id, [source], [id], [id]);
        var amendment = new TypeIIPeriodAmendmentView(day, day.AddDays(1), day, day.AddDays(2),
            "reason", id, "actor", at);
        var approval = new TypeIIPeriodCloseApprovalView([id], "rationale", id, "lead", "approver", at, 2);
        var snapshot = new TypeIIPeriodCloseSnapshotView(id, 1, [source], [id], [id], "hash", null,
            null, [], [], id, "lead", "actor", at)
        { OriginalExpectedRevision = 2 };

        // Act
        var contentBytes = JsonSerializer.SerializeToUtf8Bytes(content, CompatibilityJsonContext.Get<TypeIIPeriodCloseSnapshotContent>());
        var amendmentBytes = JsonSerializer.SerializeToUtf8Bytes(amendment, CompatibilityJsonContext.Get<TypeIIPeriodAmendmentView>());
        var approvalBytes = JsonSerializer.SerializeToUtf8Bytes(approval, CompatibilityJsonContext.Get<TypeIIPeriodCloseApprovalView>());
        var snapshotBytes = JsonSerializer.SerializeToUtf8Bytes(snapshot, CompatibilityJsonContext.Get<TypeIIPeriodCloseSnapshotView>());

        // Assert
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(content), contentBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(amendment), amendmentBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(approval), approvalBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(snapshot), snapshotBytes);
    }

    [Fact]
    public void ShouldPreserveLegacyDigestBytesGivenMethodologyContributionState()
    {
        // Arrange
        var id = Uuid.Parse("00000001-1111-4111-8111-000000000001", System.Globalization.CultureInfo.InvariantCulture);
        var at = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var content = new MethodologyTemplateRecordContent("access", "control", "Access", "Summary", []);
        var review = new MethodologyTemplateReviewView(id, "accepted", "reviewed", id, "reviewer", at);
        var state = new MethodologyTemplateContributionView(id, id, "proposed", 1, id, 2, content,
            "reason", id, "author", at, review, null, null, null, null, null, id, "actor", at, "hash");
        var legacy = new
        {
            state.TenantId,
            state.ContributionId,
            state.Status,
            state.Revision,
            state.SourceRecordId,
            state.SourceRecordVersion,
            state.ProposedContent,
            state.DeidentificationRationale,
            state.ProposedByMemberId,
            state.ProposedByDisplay,
            state.ProposedAt,
            state.Review,
            state.AcceptanceId,
            state.AcceptanceRationale,
            state.AcceptedByMemberId,
            state.AcceptedByDisplay,
            state.AcceptedAt,
            state.ActorMemberId,
            state.ActorDisplay,
            state.UpdatedAt,
        };

        // Act
        var stateBytes = JsonSerializer.SerializeToUtf8Bytes(ContributionDigestProjection.From(state),
            CompatibilityJsonContext.Get<ContributionDigestProjection>());
        var contentBytes = JsonSerializer.SerializeToUtf8Bytes(content,
            CompatibilityJsonContext.Get<MethodologyTemplateRecordContent>());
        var reviewBytes = JsonSerializer.SerializeToUtf8Bytes(review,
            CompatibilityJsonContext.Get<MethodologyTemplateReviewView>());
        MethodologyTemplateReviewView? missingReview = null;
        var missingBytes = JsonSerializer.SerializeToUtf8Bytes(missingReview,
            CompatibilityJsonContext.Get<MethodologyTemplateReviewView?>());

        // Assert
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(legacy), stateBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(content), contentBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(review), reviewBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(missingReview), missingBytes);
    }

    [Fact]
    public void ShouldPreserveLegacyDigestBytesGivenRolloverContentAndHistory()
    {
        // Arrange
        var id = Uuid.Parse("00000001-1111-4111-8111-000000000001", System.Globalization.CultureInfo.InvariantCulture);
        var at = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var content = new ProgramRolloverContent(id, id, id, "snapshot", id, "outcome",
            new DateOnly(2026, 1, 2), new DateOnly(2027, 1, 2), id, id, [], [], ["coverage"])
        { ProposalRationale = "reason" };
        var version = new ProgramRolloverVersionView(1, content, "hash", id, "author", at, "change");
        var approval = new ProgramRolloverApprovalView(1, "approved", "rationale", "hash", id,
            id, "lead", "approver", at);

        // Act
        var contentBytes = JsonSerializer.SerializeToUtf8Bytes(content, CompatibilityJsonContext.Get<ProgramRolloverContent>());
        var versionBytes = JsonSerializer.SerializeToUtf8Bytes(version, CompatibilityJsonContext.Get<ProgramRolloverVersionView>());
        var approvalBytes = JsonSerializer.SerializeToUtf8Bytes(approval, CompatibilityJsonContext.Get<ProgramRolloverApprovalView>());

        // Assert
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(content), contentBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(version), versionBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(approval), approvalBytes);
    }

    [Fact]
    public void ShouldPreserveLegacyDigestBytesGivenExaminationAndPackageContent()
    {
        // Arrange
        var id = Uuid.Parse("00000001-1111-4111-8111-000000000001", System.Globalization.CultureInfo.InvariantCulture);
        var reference = new ExaminationContentReference("assessment", id, id, 2, "hash");
        var signer = new ManagementAssertionSigner(id, "Lead");
        var outcome = new AuditOutcomeContent(id, "program", id, "snapshot", id, 1, id,
            "manifest", "auditor", "clean", "summary", "report", null, null, new DateOnly(2026, 1, 2));
        var signOff = new ExaminationSignOffContent(id, "program", id, "snapshot", id, 1, id,
            "manifest", id, 1, "assertion", id, "letter", id, "outcome", [reference], [id],
            [id], "approve", "comments", [signer])
        {
            Commitments = [new(id, "follow up", id, new DateOnly(2026, 2, 3), "finding", id, 1, "source")],
        };
        var assertion = new ManagementAssertionContent(id, "program", id, "snapshot", id, "description",
            id, 1, id, "manifest", "authored", null, "assertion", [reference], [signer]);
        var output = new AuditPackageBuildOutput(id, "manifest", [], id, "archive", 42, null);
        AuditPackageBuildOutput? missingOutput = null;

        // Act
        var outcomeBytes = JsonSerializer.SerializeToUtf8Bytes(outcome, CompatibilityJsonContext.Get<AuditOutcomeContent>());
        var signOffBytes = JsonSerializer.SerializeToUtf8Bytes(signOff, CompatibilityJsonContext.Get<ExaminationSignOffContent>());
        var assertionBytes = JsonSerializer.SerializeToUtf8Bytes(assertion, CompatibilityJsonContext.Get<ManagementAssertionContent>());
        var outputBytes = JsonSerializer.SerializeToUtf8Bytes(output, CompatibilityJsonContext.Get<AuditPackageBuildOutput>());
        var missingBytes = JsonSerializer.SerializeToUtf8Bytes(missingOutput, CompatibilityJsonContext.Get<AuditPackageBuildOutput?>());

        // Assert
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(outcome), outcomeBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(signOff), signOffBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(assertion), assertionBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(output), outputBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(missingOutput), missingBytes);
    }

    [Fact]
    public void ShouldPreserveExistingCursorJsonGivenGeneratedMetadata()
    {
        // Arrange
        var cursor = new ApplicationRelationshipPaging.RelationshipCursorPayload(
            "tenant", "application", "actor", 50, 2, 3, "fingerprint");

        // Act
        var json = JsonSerializer.Serialize(cursor,
            CompatibilityJsonContext.Get<ApplicationRelationshipPaging.RelationshipCursorPayload>());

        // Assert
        Assert.Equal("{\"TenantId\":\"tenant\",\"ApplicationId\":\"application\",\"ActorId\":\"actor\",\"Limit\":50,\"Offset\":2,\"VisibleRelationshipRevision\":3,\"VisibleRowsFingerprint\":\"fingerprint\"}", json);
        Assert.Equal(cursor, JsonSerializer.Deserialize(json,
            CompatibilityJsonContext.Get<ApplicationRelationshipPaging.RelationshipCursorPayload>()));
    }

    [Fact]
    public void ShouldPreserveLegacyBytesGivenFindingAndOpeningInputs()
    {
        // Arrange
        var id = Uuid.Empty;
        var finding = new FindingContentIdentityFactory.FindingSourceContent(id, id, id, 1,
            new FindingSource("manual", null, null, "source"), "title", "description", "high",
            "scope", id, new DateOnly(2026, 1, 2), null, "open", [new FindingLink("risk", "r")],
            [], [], [], [], new ActorReference("member", "id", "name"),
            new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero));
        var opening = new StartTypeIIObservationPeriodHandler.OpeningManifest(id, id, id, id, id, 1,
            "plan", id, "baseline", id, "outcome", id, "description", [], []);
        var plan = new TypeIIPlanContent(id, id, "snapshot", id, new DateOnly(2026, 1, 2),
            new DateOnly(2026, 2, 2), "firm", ["security"], id, id, [], [], [], [], []);
        var letter = new ManagementRepresentationLetterContent(id, "program", id, 1, id, "manifest",
            id, 2, "assertion", "source", "reference", id, "artifact", new DateOnly(2026, 1, 2), []);
        IEnumerable<string[]> rows = new[] { new[] { "a", "b" }, new[] { "c", "d" } };
        var node = JsonNode.Parse("{\"content\":{\"version\":1},\"prior\":null}")!.AsObject();

        // Act
        var findingBytes = JsonSerializer.SerializeToUtf8Bytes(finding,
            CompatibilityJsonContext.Get<FindingContentIdentityFactory.FindingSourceContent>());
        var openingBytes = JsonSerializer.SerializeToUtf8Bytes(opening,
            CompatibilityJsonContext.Get<StartTypeIIObservationPeriodHandler.OpeningManifest>());
        var planBytes = JsonSerializer.SerializeToUtf8Bytes(plan, CompatibilityJsonContext.Get<TypeIIPlanContent>());
        var letterBytes = JsonSerializer.SerializeToUtf8Bytes(letter,
            CompatibilityJsonContext.Get<ManagementRepresentationLetterContent>());
        var rowBytes = JsonSerializer.SerializeToUtf8Bytes(rows, CompatibilityJsonContext.Get<IEnumerable<string[]>>());
        var nodeBytes = JsonSerializer.SerializeToUtf8Bytes(node, CompatibilityJsonContext.Get<JsonObject>());

        // Assert
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(finding),
            findingBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(opening),
            openingBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(plan),
            planBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(letter), letterBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(rows),
            rowBytes);
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(node),
            nodeBytes);
    }
}
