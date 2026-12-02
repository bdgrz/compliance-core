using Bdgrz.Compliance.Hosting.Persistence;
using Cntryl.Fitz.Testing;
using Bdgrz.Compliance.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Bdgrz.Compliance.Features.AdvisorCollaboration.Services;
using Bdgrz.Compliance.Features.AuditPackages.Models;
using Bdgrz.Compliance.Features.AuditPackages.Rules;
using Bdgrz.Compliance.Features.Content.Contracts;
using Bdgrz.Compliance.Features.Content.Persistence;
using Bdgrz.Compliance.Features.Controls.Rules;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.Evidence.Rules;
using Bdgrz.Compliance.Features.Evidence.Services;
using Bdgrz.Compliance.Features.Incidents.Rules;
using Bdgrz.Compliance.Features.NativeOperations.Models;
using Bdgrz.Compliance.Features.Operations.Models;
using Bdgrz.Compliance.Features.Operations.Rules;
using Bdgrz.Compliance.Features.Policies.Rules;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Programs.Readers;
using Bdgrz.Compliance.Features.Providers.Rules;
using Bdgrz.Compliance.Features.Readiness.Models;
using Bdgrz.Compliance.Features.Responsibilities.Models;
using Bdgrz.Compliance.Features.Snapshots.Projections;
using Bdgrz.Compliance.Features.TechnologyInventory.Models;
using Bdgrz.Compliance.Features.Tenants.Processes;
using Bdgrz.Compliance.Tests.Features.AccessControl.Tests;
using Bdgrz.Compliance.Tests.Features.AccessReviews.Tests;
using Bdgrz.Compliance.Tests.Features.Applications.Tests;
using Bdgrz.Compliance.Tests.Features.AuditPackages.Tests;
using Bdgrz.Compliance.Tests.Features.AuditPopulations.Tests;
using Bdgrz.Compliance.Tests.Features.Boundaries.Tests;
using Bdgrz.Compliance.Tests.Features.Changes.Tests;
using Bdgrz.Compliance.Tests.Features.Commitments.Tests;
using Bdgrz.Compliance.Tests.Features.ControlMappings.Tests;
using Bdgrz.Compliance.Tests.Features.Controls.Tests;
using Bdgrz.Compliance.Tests.Features.Evaluations.Tests;
using Bdgrz.Compliance.Tests.Features.Evidence.Tests;
using Bdgrz.Compliance.Tests.Features.Examinations.Tests;
using Bdgrz.Compliance.Tests.Features.Incidents.Tests;
using Bdgrz.Compliance.Tests.Features.Independence.Tests;
using Bdgrz.Compliance.Tests.Features.MethodologyTemplates.Tests;
using Bdgrz.Compliance.Tests.Features.NamedRecords.Tests;
using Bdgrz.Compliance.Tests.Features.NativeOperations.Tests;
using Bdgrz.Compliance.Tests.Features.Operations.Tests;
using Bdgrz.Compliance.Tests.Features.Policies.Tests;
using Bdgrz.Compliance.Tests.Features.PolicyDistribution.Tests;
using Bdgrz.Compliance.Tests.Features.Programs.Tests;
using Bdgrz.Compliance.Tests.Features.Providers.Tests;
using Bdgrz.Compliance.Tests.Features.Readiness.Tests;
using Bdgrz.Compliance.Tests.Features.Remediation.Tests;
using Bdgrz.Compliance.Tests.Features.Retention.Tests;
using Bdgrz.Compliance.Tests.Features.Risks.Tests;
using Bdgrz.Compliance.Tests.Features.TechnologyInventory.Tests;
using Bdgrz.Compliance.Tests.Features.Tenants.Tests;
using Bdgrz.Compliance.Tests.Features.UserIdentities.Tests;
using Bdgrz.Compliance.Tests.Features.Work.Tests;
using Bdgrz.Compliance.Tests.Features.Workforce.Tests;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.AdvisorCollaboration.Commands;
using Bdgrz.Compliance.Features.AdvisorCollaboration.Handlers;
using Bdgrz.Compliance.Features.AdvisorCollaboration.Models;
using Bdgrz.Compliance.Features.AdvisorCollaboration.Queries;
using Bdgrz.Compliance.Features.AdvisorCollaboration.Readers;
using Bdgrz.Compliance.Features.Boundaries.Models;
using Bdgrz.Compliance.Features.Boundaries.Readers;
using Bdgrz.Compliance.Features.Controls.Aggregates;
using Bdgrz.Compliance.Features.Controls.Models;
using Bdgrz.Compliance.Features.Controls.Readers;
using Bdgrz.Compliance.Features.Evidence.Aggregates;
using Bdgrz.Compliance.Features.Evidence.Commands;
using Bdgrz.Compliance.Features.Policies.Aggregates;
using Bdgrz.Compliance.Features.Policies.Models;
using Bdgrz.Compliance.Features.Policies.Readers;
using Bdgrz.Compliance.Features.Readiness.Readers;
using Bdgrz.Compliance.Features.Responsibilities.Commands;
using Bdgrz.Compliance.Features.Retention.Commands;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
using Bdgrz.Compliance.Features.Tenants.Authorizers;
using Bdgrz.Compliance.Tests;
namespace Bdgrz.Compliance.Tests.Features.AdvisorCollaboration.Tests;

public sealed class AdvisorRecordVersionResolverTests
{
    static readonly DateTimeOffset Now = new(2026, 10, 17, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ShouldAcceptCurrentControlDraftGivenExactProgramSelection()
    {
        // Arrange
        await using var fixture = new Fixture();
        var control = await fixture.SeedControlAsync();
        var selection = AdvisorRecordVersion.ControlDraft(control.Id, control.DraftVersionId,
            control.Revision);

        // Act
        var result = await fixture.Resolver().RequireCurrentAsync(fixture.TenantId,
            fixture.ProgramId, [selection], TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
    }

    [Fact]
    public async Task ShouldReturnExactControlDraftContentGivenCurrentSelectedSource()
    {
        // Arrange
        await using var fixture = new Fixture();
        var control = await fixture.SeedControlAsync();
        var selected = AdvisorRecordVersion.ControlDraft(control.Id, control.DraftVersionId,
            control.Revision);
        var reader = new AdvisorSharedSourceReader(fixture.Controls, fixture.PolicySources, fixture.Resolver(),
            fixture.Metadata, new BoundaryReader(null), fixture.Readiness);
        var handoffId = Uuid.CreateVersion4();

        // Act
        var result = await reader.GetAsync(fixture.TenantId, fixture.ProgramId, handoffId,
            selected, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(control.CurrentContent),
            System.Text.Json.JsonSerializer.Serialize(result.Value.ControlDraftContent));
        Assert.Equal(selected, result.Value.SelectedSource);
        Assert.Null(result.Value.ControlVersion);
        Assert.Null(result.Value.EvidenceArtifact);
    }

    [Fact]
    public async Task ShouldRejectStaleControlDraftGivenNewerCurrentRevision()
    {
        // Arrange
        await using var fixture = new Fixture();
        var control = await fixture.SeedControlAsync();
        var selection = AdvisorRecordVersion.ControlDraft(control.Id, control.DraftVersionId,
            control.Revision + 1);

        // Act
        var result = await fixture.Resolver().RequireCurrentAsync(fixture.TenantId,
            fixture.ProgramId, [selection], TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
    }

    [Fact]
    public async Task ShouldAcceptApprovedControlGivenExactImmutableVersion()
    {
        // Arrange
        await using var fixture = new Fixture();
        var control = await fixture.SeedApprovedControlAsync();
        var version = Assert.Single(control.ReadVersions());
        var selection = AdvisorRecordVersion.ControlVersion(control.Id, version.VersionId,
            version.Revision);

        // Act
        var result = await fixture.Resolver().RequireCurrentAsync(fixture.TenantId,
            fixture.ProgramId, [selection], TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
    }

    [Fact]
    public async Task ShouldRejectSupersededApprovedControlGivenOlderExactVersion()
    {
        // Arrange
        await using var fixture = new Fixture();
        var control = await fixture.SeedControlWithSuccessorAsync();
        var superseded = control.ReadVersions()[0];
        var selection = AdvisorRecordVersion.ControlVersion(control.Id, superseded.VersionId,
            superseded.Revision);

        // Act
        var result = await fixture.Resolver().RequireCurrentAsync(fixture.TenantId,
            fixture.ProgramId, [selection], TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
    }

    [Fact]
    public async Task ShouldAcceptPolicyDraftGivenCurrentExactRevision()
    {
        // Arrange
        await using var fixture = new Fixture();
        var policy = await fixture.SeedPolicyDraftAsync();
        var selection = AdvisorRecordVersion.PolicyDraft(policy.Id, policy.Revision);

        // Act
        var result = await fixture.Resolver().RequireCurrentAsync(fixture.TenantId,
            fixture.ProgramId, [selection], TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
    }

    [Fact]
    public async Task ShouldAcceptApprovedPolicyGivenExactNumericVersion()
    {
        // Arrange
        await using var fixture = new Fixture();
        var policy = await fixture.SeedApprovedPolicyAsync();
        var version = Assert.Single(policy.ReadVersions());
        var selection = AdvisorRecordVersion.PolicyVersion(policy.Id, version.Version,
            version.Revision);

        // Act
        var result = await fixture.Resolver().RequireCurrentAsync(fixture.TenantId,
            fixture.ProgramId, [selection], TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
    }

    [Fact]
    public async Task ShouldRejectSupersededApprovedPolicyGivenOlderNumericVersion()
    {
        // Arrange
        await using var fixture = new Fixture();
        var policy = await fixture.SeedPolicyWithSuccessorAsync();
        var superseded = policy.ReadVersions()[0];
        var selection = AdvisorRecordVersion.PolicyVersion(policy.Id, superseded.Version,
            superseded.Revision);

        // Act
        var result = await fixture.Resolver().RequireCurrentAsync(fixture.TenantId,
            fixture.ProgramId, [selection], TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
    }

    [Fact]
    public async Task ShouldAcceptBoundaryQuestionGivenExactDraftEntry()
    {
        // Arrange
        await using var fixture = new Fixture();
        var boundaryId = Uuid.CreateVersion4();
        var versionId = Uuid.CreateVersion4();
        var entryId = Uuid.CreateVersion4();
        var version = new BoundaryVersionView(fixture.TenantId, boundaryId, fixture.ProgramId,
            versionId, 3, new BoundaryContent("Scope", "readiness", [],
                [new(entryId, "question", "control", "AC-01", null, "Owner",
                    "Confirm the population", true)]), "draft", null,
            fixture.MemberId, "Lead", Now);
        var reader = new BoundaryReader(new BoundaryView(fixture.TenantId, boundaryId,
            fixture.ProgramId, version, null, null, 5));
        var selection = AdvisorRecordVersion.BoundaryQuestion(boundaryId, entryId, versionId, 3);

        // Act
        var result = await fixture.Resolver(boundaries: reader).RequireCurrentAsync(
            fixture.TenantId, fixture.ProgramId, [selection], TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
    }

    [Fact]
    public async Task ShouldRejectBoundaryQuestionGivenEntryAbsentFromExactVersion()
    {
        // Arrange
        await using var fixture = new Fixture();
        var boundaryId = Uuid.CreateVersion4();
        var versionId = Uuid.CreateVersion4();
        var entryId = Uuid.CreateVersion4();
        var version = new BoundaryVersionView(fixture.TenantId, boundaryId, fixture.ProgramId,
            versionId, 3, new BoundaryContent("Scope", "readiness", [],
                [new(Uuid.CreateVersion4(), "question", "control", "AC-01", null, "Owner",
                    "Confirm the population", true)]), "draft", null,
            fixture.MemberId, "Lead", Now);
        var reader = new BoundaryReader(new BoundaryView(fixture.TenantId, boundaryId,
            fixture.ProgramId, version, null, null, 5));
        var selection = AdvisorRecordVersion.BoundaryQuestion(boundaryId, entryId, versionId, 3);

        // Act
        var result = await fixture.Resolver(boundaries: reader).RequireCurrentAsync(
            fixture.TenantId, fixture.ProgramId, [selection], TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
    }

    [Fact]
    public async Task ShouldRejectBoundaryQuestionGivenSupersededVersion()
    {
        // Arrange
        await using var fixture = new Fixture();
        var boundaryId = Uuid.CreateVersion4();
        var selectedVersionId = Uuid.CreateVersion4();
        var currentVersionId = Uuid.CreateVersion4();
        var entryId = Uuid.CreateVersion4();
        var selectedVersion = new BoundaryVersionView(fixture.TenantId, boundaryId,
            fixture.ProgramId, selectedVersionId, 3, new BoundaryContent("Old scope", "readiness",
                [], [new(entryId, "question", "control", "AC-01", null, "Owner",
                    "Confirm the population", true)]), "superseded", null,
            fixture.MemberId, "Lead", Now);
        var currentVersion = selectedVersion with
        {
            VersionId = currentVersionId,
            Revision = 5,
            Content = new BoundaryContent("Current scope", "readiness", [], []),
            Status = "approved",
        };
        var reader = new BoundaryReader(new BoundaryView(fixture.TenantId, boundaryId,
            fixture.ProgramId, null, currentVersion, null, 5), selectedVersion);
        var selection = AdvisorRecordVersion.BoundaryQuestion(boundaryId, entryId,
            selectedVersionId, 3);

        // Act
        var result = await fixture.Resolver(boundaries: reader).RequireCurrentAsync(
            fixture.TenantId, fixture.ProgramId, [selection], TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
    }

    [Fact]
    public async Task ShouldAcceptReadinessGapGivenLatestAssessmentFingerprint()
    {
        // Arrange
        await using var fixture = new Fixture();
        var gapId = Uuid.CreateVersion4();
        var assessmentId = Uuid.CreateVersion4();
        const string fingerprint = "a4f7c33f90bb60b48d55e5fc80bde66920d41fb327fbd91424f24ba7a42a26d0";
        var assessment = new ReadinessAssessmentView(fixture.TenantId, fixture.ProgramId,
            assessmentId, 4, "rules-v1", Now, null, fingerprint, [], [],
            [new(gapId, "control", "AC-01", "rule-1", "The control is missing", [])],
            0, 1, ActorReference.ForMember(fixture.MemberId, "Lead"), Now, null);
        var reader = await fixture.SeedReadinessAsync(assessmentId, assessment);
        var selection = AdvisorRecordVersion.ReadinessGap(gapId, assessmentId, fingerprint);

        // Act
        var result = await fixture.Resolver(readiness: reader).RequireCurrentAsync(
            fixture.TenantId, fixture.ProgramId, [selection], TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
    }

    [Fact]
    public async Task ShouldRejectReadinessGapGivenSupersededAssessment()
    {
        // Arrange
        await using var fixture = new Fixture();
        var gapId = Uuid.CreateVersion4();
        var assessmentId = Uuid.CreateVersion4();
        var latestAssessmentId = Uuid.CreateVersion4();
        const string fingerprint = "a4f7c33f90bb60b48d55e5fc80bde66920d41fb327fbd91424f24ba7a42a26d0";
        var assessment = new ReadinessAssessmentView(fixture.TenantId, fixture.ProgramId,
            assessmentId, 4, "rules-v1", Now, null, fingerprint, [], [],
            [new(gapId, "control", "AC-01", "rule-1", "The control is missing", [])],
            0, 1, ActorReference.ForMember(fixture.MemberId, "Lead"), Now, null);
        var reader = await fixture.SeedReadinessAsync(latestAssessmentId, assessment);
        var selection = AdvisorRecordVersion.ReadinessGap(gapId, assessmentId, fingerprint);

        // Act
        var result = await fixture.Resolver(readiness: reader).RequireCurrentAsync(
            fixture.TenantId, fixture.ProgramId, [selection], TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
    }

    [Fact]
    public async Task ShouldAcceptEvidenceArtifactGivenCurrentProgramSupportLink()
    {
        // Arrange
        await using var fixture = new Fixture();
        var control = await fixture.SeedControlAsync();
        var artifact = await fixture.SeedArtifactAsync();
        var request = new LinkEvidenceSupport(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, artifact.Id,
            "control", control.Id, control.Revision, new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31), "Design review", "Supports the control design.", 0);
        var linkedArtifactRevision = artifact.Revision;
        var support = new EvidenceSupport(fixture.TenantId, fixture.ProgramId,
            EvidenceSupport.IdFor(request));
        Assert.Null(support.Link(request, linkedArtifactRevision, artifact.ContentSha256!,
            ActorReference.ForMember(fixture.MemberId, "Lead"), Now));
        await fixture.Writer.SaveAsync(support, fixture.SystemDispatch, TestContext.Current.CancellationToken);
        Assert.Null(artifact.RecordDownload(linkedArtifactRevision, Uuid.CreateVersion4(),
            "Advisor review", ActorReference.ForMember(fixture.MemberId, "Lead"),
            Now.AddMinutes(1), artifact.ContentSha256!, artifact.ContentLength!.Value));
        await fixture.Writer.SaveAsync(artifact, fixture.SystemDispatch, TestContext.Current.CancellationToken);
        var metadata = await fixture.Metadata.GetAsync(fixture.TenantId, artifact.Id,
            CancellationToken.None);
        Assert.True(metadata.IsSuccess, metadata.Error?.Message);
        var selection = AdvisorRecordVersion.EvidenceArtifact(artifact.Id, linkedArtifactRevision,
            (ulong)linkedArtifactRevision, metadata.Value.ContentSha256, support.Id);

        // Act
        var result = await fixture.Resolver().RequireCurrentAsync(fixture.TenantId,
            fixture.ProgramId, [selection], TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
    }

    [Fact]
    public async Task ShouldRejectNewRelianceGivenWithdrawnExistingEvidenceSupport()
    {
        // Arrange
        await using var fixture = new Fixture();
        var (support, selected) = await fixture.SeedSupportAsync();
        await fixture.WithdrawAsync(support);

        // Act
        var result = await fixture.Resolver().RequireCurrentAsync(fixture.TenantId,
            fixture.ProgramId, [selected], TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        var retained = await fixture.Reader.HydrateAsync(EvidenceSupport.ForVerification(
            fixture.TenantId, support.Id), TestContext.Current.CancellationToken);
        Assert.NotNull(retained.Current);
        Assert.NotNull(retained.Withdrawal);
        Assert.Equal(2, retained.Revision);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldHideActualExistingSupportGivenDifferentProgramOrTenant(bool foreignTenant)
    {
        // Arrange
        await using var fixture = new Fixture();
        var (support, selected) = await fixture.SeedSupportAsync(
            foreignTenant ? Uuid.CreateVersion4() : fixture.TenantId,
            foreignTenant ? fixture.ProgramId : Uuid.CreateVersion4());
        Assert.NotNull((await fixture.Reader.HydrateAsync(EvidenceSupport.ForVerification(
            support.Current!.TenantId, support.Id), TestContext.Current.CancellationToken)).Current);

        // Act
        var result = await fixture.Resolver().RequireCurrentAsync(fixture.TenantId,
            fixture.ProgramId, [selected], TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, result.Error?.Kind);
    }

    [Fact]
    public async Task ShouldRefuseNewHandoffChangesAndRetainAcceptedCreateGivenWithdrawnSupport()
    {
        // Arrange
        await using var fixture = new Fixture();
        var (support, selected) = await fixture.SeedSupportAsync();
        var handoffId = Uuid.CreateVersion4();
        var original = new CreateAdvisorHandoff(fixture.TenantId, fixture.ProgramId,
            handoffId, [selected], "Exact evidence", AdvisorHost.Expiry);
        Assert.True((await fixture.CreateHandler.HandleAsync(fixture.Http(original),
            CancellationToken.None)).IsSuccess);
        var prior = await fixture.Handoffs.ReadAsync(fixture.TenantId, fixture.ProgramId, handoffId, TestContext.Current.CancellationToken);
        var newHandoffId = Uuid.CreateVersion4();
        await fixture.WithdrawAsync(support);

        // Act
        var create = await fixture.CreateHandler.HandleAsync(fixture.Http(original with
        { HandoffId = newHandoffId }), CancellationToken.None);
        var revise = await fixture.ReviseHandler.HandleAsync(fixture.Http(new ReviseAdvisorHandoffSelection(
            Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, handoffId, 1,
            [selected], "Reconsider the evidence")), CancellationToken.None);
        var ready = await fixture.ReadyHandler.HandleAsync(fixture.Http(new MarkAdvisorHandoffReadyForReview(
            Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, handoffId, 1)), CancellationToken.None);
        var preview = await new PreviewAdvisorHandoffHandler(fixture.Handoffs, fixture.Resolver(),
            fixture.SharedSources, fixture.Clock).HandleAsync(fixture.Http(new PreviewAdvisorHandoff(
            fixture.TenantId, fixture.ProgramId, handoffId)), CancellationToken.None);
        var retry = await fixture.CreateHandler.HandleAsync(fixture.Http(original), CancellationToken.None);
        var after = await fixture.Handoffs.ReadAsync(fixture.TenantId, fixture.ProgramId, handoffId, TestContext.Current.CancellationToken);
        var absent = await fixture.Handoffs.ReadAsync(fixture.TenantId, fixture.ProgramId, newHandoffId, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, create.Error?.Kind);
        Assert.Equal(RequestErrorKind.Conflict, revise.Error?.Kind);
        Assert.Equal(RequestErrorKind.Conflict, ready.Error?.Kind);
        Assert.Equal(RequestErrorKind.Conflict, preview.Error?.Kind);
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.False(absent.IsCreated);
        Assert.Equal(prior.Revision, after.Revision);
        Assert.Equal(prior.SelectionManifest, after.SelectionManifest);
        Assert.Equal(prior.Selection, after.Selection);
        Assert.Equal("draft", after.Status);
        Assert.Single(after.Facts);
    }

    [Fact]
    public async Task ShouldRetainExactSharedEvidenceGivenSupportWithdrawnAfterHandoffWasReady()
    {
        // Arrange
        await using var fixture = new Fixture();
        var (support, selected) = await fixture.SeedSupportAsync();
        var handoffId = Uuid.CreateVersion4();
        var create = new CreateAdvisorHandoff(fixture.TenantId, fixture.ProgramId, handoffId,
            [selected], "Exact evidence", AdvisorHost.Expiry);
        Assert.True((await fixture.CreateHandler.HandleAsync(fixture.Http(create), CancellationToken.None)).IsSuccess);
        Assert.True((await fixture.ReadyHandler.HandleAsync(fixture.Http(new MarkAdvisorHandoffReadyForReview(
            Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, handoffId, 1)), CancellationToken.None)).IsSuccess);
        var handler = new GetAdvisorSharedSourceHandler(fixture.Handoffs, fixture.SharedSources, fixture.Clock);
        var query = new GetAdvisorSharedSource(fixture.TenantId, fixture.ProgramId, handoffId,
            selected.SourceFamily, selected.RecordId);
        var before = await handler.HandleAsync(fixture.Http(query), CancellationToken.None);
        Assert.True(before.IsSuccess, before.Error?.Message);
        var handoffBefore = await fixture.Handoffs.ReadAsync(fixture.TenantId, fixture.ProgramId, handoffId, TestContext.Current.CancellationToken);
        await fixture.WithdrawAsync(support);

        // Act
        var retained = await handler.HandleAsync(fixture.Http(query), CancellationToken.None);
        var newReliance = await fixture.Resolver().RequireCurrentAsync(fixture.TenantId,
            fixture.ProgramId, [selected], TestContext.Current.CancellationToken);
        var handoffAfter = await fixture.Handoffs.ReadAsync(fixture.TenantId, fixture.ProgramId, handoffId, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(retained.IsSuccess, retained.Error?.Message);
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(before.Value),
            System.Text.Json.JsonSerializer.Serialize(retained.Value));
        Assert.Equal(selected, retained.Value.SelectedSource);
        Assert.Equal(handoffBefore.SelectionManifest, handoffAfter.SelectionManifest);
        Assert.Equal(handoffBefore.Revision, handoffAfter.Revision);
        Assert.Equal(RequestErrorKind.Conflict, newReliance.Error?.Kind);

        // An old selection never bypasses the handoff's existing expiry authority.
        fixture.Clock.Advance(TimeSpan.FromDays(400));
        var expired = await handler.HandleAsync(fixture.Http(query), CancellationToken.None);
        Assert.Equal(RequestErrorKind.NotFound, expired.Error?.Kind);
    }

    [Fact]
    public async Task ShouldRefusePreviewGivenSupportWithdrawnWhileReadingSelectedEvidence()
    {
        // Arrange
        await using var fixture = new Fixture();
        var (support, selected) = await fixture.SeedSupportAsync();
        var handoffId = Uuid.CreateVersion4();
        var create = new CreateAdvisorHandoff(fixture.TenantId, fixture.ProgramId, handoffId,
            [selected], "Exact evidence", AdvisorHost.Expiry);
        Assert.True((await fixture.CreateHandler.HandleAsync(fixture.Http(create), CancellationToken.None)).IsSuccess);
        var sources = new AfterReadSourceReader(fixture.SharedSources, () => fixture.WithdrawAsync(support));
        var handler = new PreviewAdvisorHandoffHandler(fixture.Handoffs, fixture.Resolver(), sources, fixture.Clock);

        // Act
        var result = await handler.HandleAsync(fixture.Http(new PreviewAdvisorHandoff(
            fixture.TenantId, fixture.ProgramId, handoffId)), CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal(1, (await fixture.Handoffs.ReadAsync(fixture.TenantId, fixture.ProgramId, handoffId, TestContext.Current.CancellationToken)).Revision);
    }

    [Fact]
    public async Task ShouldRejectLegacyUuidPairGivenUnresolvedSourceFamily()
    {
        // Arrange
        await using var fixture = new Fixture();
        var selection = new AdvisorRecordVersion(Uuid.CreateVersion4(), Uuid.CreateVersion4());

        // Act
        var result = await fixture.Resolver().RequireCurrentAsync(fixture.TenantId,
            fixture.ProgramId, [selection], TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Validation, result.Error?.Kind);
    }

    [Fact]
    public async Task ShouldHideEvidenceSupportOutsideRequestedProgramGivenTenantArtifact()
    {
        // Arrange
        await using var fixture = new Fixture();
        var selection = AdvisorRecordVersion.EvidenceArtifact(Uuid.CreateVersion4(), 2, 2,
            new string('a', 64), Uuid.CreateVersion4());

        // Act
        var result = await fixture.Resolver().RequireCurrentAsync(fixture.TenantId,
            fixture.ProgramId, [selection], TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, result.Error?.Kind);
    }

    sealed class Fixture : IAsyncDisposable
    {
        readonly ServiceProvider _provider;
        readonly AsyncServiceScope _scope;
        public Uuid TenantId { get; } = Uuid.CreateVersion4();
        public Uuid ProgramId { get; } = Uuid.CreateVersion4();
        public Uuid MemberId { get; } = Uuid.CreateVersion4();
        public IAggregateReader Reader { get; }
        public IAggregateWriter Writer { get; }
        public IDomainEventReader Events { get; }
        public EvidenceArtifactMetadataRead Metadata { get; }
        public ReadinessReader Readiness { get; }
        public IImmutableContentStore Content => _scope.ServiceProvider.GetRequiredService<IImmutableContentStore>();
        public ControlReader Controls => new(Reader, Events, Content);
        public PolicyReader PolicySources => new(Reader, Events, Content);
        public RequestDispatchContext SystemDispatch { get; } =
            new(RequestActor.System);
        public AdvisorHost.HostClock Clock { get; } = new(Now);
        public AdvisorHandoffReader Handoffs => new(Reader, Content, Events);
        AdvisorUnitOperation Unit => new(new NativeOperationExecutor(Reader,
            _scope.ServiceProvider.GetRequiredService<IAggregateExecutor>(), Content), Content);
        public CreateAdvisorHandoffHandler CreateHandler => new(Unit, Handoffs, Resolver(), Content, Clock);
        public ReviseAdvisorHandoffSelectionHandler ReviseHandler => new(Unit, Handoffs, Resolver(), Content, Clock);
        public MarkAdvisorHandoffReadyForReviewHandler ReadyHandler => new(Unit, Handoffs, Resolver(), Clock);
        public AdvisorSharedSourceReader SharedSources => new(Controls, PolicySources, Resolver(),
            Metadata, new BoundaryReader(null), Readiness);

        public Cntryl.Portia.RequestContext<T> Http<T>(T request) where T : IRequestBase => new(request,
            new RequestDispatchContext(AdvisorHost.Personal(MemberId), new HttpInvocation("PUT",
                "/api/v1/advisor-handoffs/test", "/api/v1/advisor-handoffs/test", "advisor-source-test")));

        public async Task<(EvidenceSupport Support, AdvisorRecordVersion Selected)> SeedSupportAsync(
            Uuid? tenantId = null, Uuid? programId = null)
        {
            var control = await SeedControlAsync();
            var artifact = await SeedArtifactAsync();
            var tenant = tenantId ?? TenantId;
            var program = programId ?? ProgramId;
            var request = new LinkEvidenceSupport(Uuid.CreateVersion4(), tenant, program, artifact.Id,
                "control", control.Id, control.Revision, new DateOnly(2026, 1, 1),
                new DateOnly(2026, 12, 31), "Design review", "Supports the control design.", 0);
            var support = new EvidenceSupport(tenant, program, EvidenceSupport.IdFor(request));
            Assert.Null(support.Link(request, artifact.Revision, artifact.ContentSha256!,
                ActorReference.ForMember(MemberId, "Lead"), Now));
            await Writer.SaveAsync(support, SystemDispatch);
            return (support, AdvisorRecordVersion.EvidenceArtifact(artifact.Id, artifact.Revision,
                (ulong)artifact.Revision, artifact.ContentSha256!, support.Id));
        }

        public async Task WithdrawAsync(EvidenceSupport support)
        {
            var owner = await Reader.HydrateAsync(EvidenceSupport.ForVerification(
                support.Current!.TenantId, support.Id));
            var request = new WithdrawEvidenceSupport(Uuid.CreateVersion4(), owner.Current!.TenantId,
                owner.Current.ProgramId, owner.Id, 1, "The assertion was mistaken.");
            Assert.Null(owner.Withdraw(request, ActorReference.ForMember(MemberId, "Lead"), Now.AddMinutes(1)));
            await Writer.SaveAsync(owner, SystemDispatch);
        }


        public Fixture()
        {
            var services = new ServiceCollection();
            var store = new InMemoryEventStore();
            services.AddSingleton<IEventStore>(store);
            services.AddSingleton<IDomainEventReader>(store);
            services.AddSingleton<IImmutableContentStore>(new FitzKvImmutableContentStore(
                new PersistenceKvClient(new InMemoryKvClient())));
            services.AddPortia();
            _provider = services.BuildServiceProvider(new ServiceProviderOptions
            {
                ValidateScopes = true,
            });
            _scope = _provider.CreateAsyncScope();
            Reader = _scope.ServiceProvider.GetRequiredService<IAggregateReader>();
            Writer = _scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
            Events = _scope.ServiceProvider.GetRequiredService<IDomainEventReader>();
            Metadata = new EvidenceArtifactMetadataRead(Reader, Events);
            Readiness = new ReadinessReader(Reader, _scope.ServiceProvider.GetRequiredService<IImmutableContentStore>(), Events);
        }

        public AdvisorRecordVersionResolver Resolver(IBoundaryDirectoryReader? boundaries = null,
            ReadinessReader? readiness = null) => new(Reader, Controls, PolicySources, Metadata,
            new EvidenceSupportTargetSource(Reader, Controls, EmptyOperations.Reader(Reader, Events), EmptyOperations.Evaluations(Reader, Events)), boundaries ?? new BoundaryReader(null),
            readiness ?? Readiness);

        public async Task<ReadinessReader> SeedReadinessAsync(Uuid latest, ReadinessAssessmentView assessment)
        {
            var content = _scope.ServiceProvider.GetRequiredService<IImmutableContentStore>();
            var executor = _scope.ServiceProvider.GetRequiredService<IAggregateExecutor>();
            var evaluation = new ReadinessEvaluation(assessment.Inputs, assessment.Findings, assessment.Gaps,
                assessment.InputFingerprint)
            { AccessReviewScopes = assessment.AccessReviewScopes };
            await ReadinessSeed.AdoptAsync(Reader, executor, content, TenantId, ProgramId,
                assessment.AssessmentId, evaluation, assessment.AsOf, MemberId, Now);
            if (latest != assessment.AssessmentId)
                await ReadinessSeed.AdoptAsync(Reader, executor, content, TenantId, ProgramId,
                    latest, evaluation, assessment.AsOf, MemberId, Now.AddMinutes(1));
            return Readiness;
        }

        public async Task<ControlRules> SeedControlAsync()
        {
            var controlId = ControlDraft.IdFor(TenantId, ProgramId, "AC-01");
            var control = new ControlRules(TenantId, controlId);
            Assert.True(control.Create(ProgramId, Uuid.CreateVersion4(), "AC-01",
                new ControlDraftContent("Access review", "Review access", "Management reviews access",
                    "The owner reviews the access list quarterly.", ["Dated approval record"]),
                MemberId, "Lead", Now).IsSuccess);
            await ControlSeeds.AppendAsync(Reader, Writer, Content, control, CancellationToken.None);
            return control;
        }

        public async Task<PolicyRules> SeedApprovedPolicyAsync()
        {
            var policy = await SeedPolicyDraftAsync();
            var author = ActorReference.ForMember(MemberId, "Author");
            var reviewerId = Uuid.CreateVersion4();
            var approverId = Uuid.CreateVersion4();
            var reviewId = Uuid.CreateVersion4();
            Assert.Null(policy.Review(ProgramId, policy.Revision, reviewId, "accept", "Reviewed",
                ActorReference.ForMember(reviewerId, "Reviewer"), reviewerId, Now.AddMinutes(1)));
            Assert.Null(policy.Approve(ProgramId, policy.Revision, Uuid.CreateVersion4(), reviewId,
                new DateOnly(2026, 1, 1), true, "Approved", null,
                ActorReference.ForMember(approverId, "Approver"), approverId,
                Now.AddMinutes(2)));
            await PolicySeeds.AppendAsync(Reader, Writer, Content, policy, CancellationToken.None);
            return policy;
        }

        public async Task<PolicyRules> SeedPolicyWithSuccessorAsync()
        {
            var policy = await SeedApprovedPolicyAsync();
            Assert.Null(policy.ProposeSuccessor(ProgramId, 1,
                new PolicyContent("Access policy v2", "Protect access", "core_security", [], 12,
                    "Access must be reviewed quarterly.", null, "Security owner", []),
                ActorReference.ForMember(MemberId, "Author"), MemberId, Now.AddMinutes(3)));
            var reviewerId = Uuid.CreateVersion4();
            var reviewId = Uuid.CreateVersion4();
            Assert.Null(policy.Review(ProgramId, policy.Revision, reviewId, "accept", "Reviewed",
                ActorReference.ForMember(reviewerId, "Reviewer"), reviewerId, Now.AddMinutes(4)));
            var approverId = Uuid.CreateVersion4();
            Assert.Null(policy.Approve(ProgramId, policy.Revision, Uuid.CreateVersion4(), reviewId,
                new DateOnly(2027, 1, 1), false, "Approved", "successor-impact",
                ActorReference.ForMember(approverId, "Approver"), approverId,
                Now.AddMinutes(5)));
            await PolicySeeds.AppendAsync(Reader, Writer, Content, policy, CancellationToken.None);
            return policy;
        }

        public async Task<PolicyRules> SeedPolicyDraftAsync()
        {
            var policy = new PolicyRules(TenantId, Policy.IdFor(TenantId, ProgramId, "POL-01"));
            var content = new PolicyContent("Access policy", "Protect access", "core_security",
                [], 12, "Access must be reviewed quarterly.", null, "Security owner", []);
            Assert.True(policy.Create(ProgramId, Uuid.CreateVersion4(), "POL-01", content,
                ActorReference.ForMember(MemberId, "Author"), MemberId, Now).IsSuccess);
            await PolicySeeds.AppendAsync(Reader, Writer, Content, policy, CancellationToken.None);
            return policy;
        }

        public async Task<ControlRules> SeedApprovedControlAsync()
        {
            var control = new ControlRules(TenantId, ControlDraft.IdFor(TenantId, ProgramId, "AC-02"));
            var authorId = MemberId;
            var ownerId = Uuid.CreateVersion4();
            var reviewerId = Uuid.CreateVersion4();
            var approverId = Uuid.CreateVersion4();
            Assert.True(control.Create(ProgramId, Uuid.CreateVersion4(), "AC-02",
                new ControlDraftContent("Access review", "Review access",
                    "Management reviews access", "The security lead reviews access quarterly.",
                    ["Dated review record"], "Security lead"), authorId, "Author", Now).IsSuccess);
            var scope = new ResponsibilityScope("control", control.Id, control.DraftVersionId,
                control.Revision);
            Assert.Null(control.AssignResponsibility(scope, Uuid.CreateVersion4(), ownerId,
                ResponsibilityType.ControlOwner, authorId, "Author", Now.AddMinutes(1), Now,
                null, []));
            var reviewId = Uuid.CreateVersion4();
            Assert.Null(control.Review(ProgramId, control.Revision, reviewId, "accept",
                "Reviewed", reviewerId, "Reviewer", Now.AddMinutes(2)));
            Assert.Null(control.Approve(ProgramId, control.Revision, Uuid.CreateVersion4(),
                reviewId, new DateOnly(2026, 1, 1), "Approved", new HashSet<Uuid> { ownerId },
                approverId, "Approver", Now.AddMinutes(3)));
            await ControlSeeds.AppendAsync(Reader, Writer, Content, control, CancellationToken.None);
            return control;
        }

        public async Task<ControlRules> SeedControlWithSuccessorAsync()
        {
            var control = await SeedApprovedControlAsync();
            var prior = control.ApprovedVersion!;
            Assert.Null(control.ProposeSuccessor(ProgramId, prior.VersionId,
                prior.Content with { Title = "Access review v2" }, MemberId, "Author",
                Now.AddMinutes(4)));
            var ownerId = Uuid.CreateVersion4();
            var scope = new ResponsibilityScope("control", control.Id, control.DraftVersionId,
                control.Revision);
            Assert.Null(control.AssignResponsibility(scope, Uuid.CreateVersion4(), ownerId,
                ResponsibilityType.ControlOwner, MemberId, "Author", Now.AddMinutes(5),
                Now.AddMinutes(3), null, []));
            var reviewId = Uuid.CreateVersion4();
            Assert.Null(control.Review(ProgramId, control.Revision, reviewId, "accept", "Reviewed",
                Uuid.CreateVersion4(), "Reviewer", Now.AddMinutes(6)));
            Assert.Null(control.Approve(ProgramId, control.Revision, Uuid.CreateVersion4(), reviewId,
                new DateOnly(2027, 1, 1), "Successor ready.", new HashSet<Uuid> { ownerId },
                Uuid.CreateVersion4(), "Approver", Now.AddMinutes(7), impactDigest: "digest"));
            await ControlSeeds.AppendAsync(Reader, Writer, Content, control, CancellationToken.None);
            return control;
        }

        public async Task<EvidenceArtifact> SeedArtifactAsync()
        {
            var artifact = new EvidenceArtifact(TenantId, Uuid.CreateVersion4());
            Assert.True(artifact.Register(new EvidenceArtifactContent("Audit evidence", null,
                    "document", "Manual upload", Now.AddMinutes(-1), new DateOnly(2026, 1, 1),
                    new DateOnly(2026, 12, 31), "restricted"), new string('a', 64), 128,
                ActorReference.ForMember(MemberId, "Collector"), Now.AddMinutes(-1)).IsSuccess);
            Assert.Null(artifact.RecordInspection(EvidenceInspectionOutcome.Clean, Now));
            await Writer.SaveAsync(artifact, SystemDispatch);
            return artifact;
        }

        public async ValueTask DisposeAsync()
        {
            await _scope.DisposeAsync();
            await _provider.DisposeAsync();
        }
    }

    sealed class AfterReadSourceReader(IAdvisorSharedSourceReader inner, Func<Task> afterRead)
        : IAdvisorSharedSourceReader
    {
        public async ValueTask<Result<AdvisorSharedSourceView>> GetAsync(Uuid tenantId, Uuid programId,
            Uuid handoffId, AdvisorRecordVersion selectedSource, CancellationToken ct = default)
        {
            var result = await inner.GetAsync(tenantId, programId, handoffId, selectedSource, ct).ConfigureAwait(false);
            await afterRead().ConfigureAwait(false);
            return result;
        }
    }

    sealed class BoundaryReader(BoundaryView? current, BoundaryVersionView? historical = null)
        : IBoundaryDirectoryReader
    {
        public ValueTask<BoundaryView?> GetAsync(Uuid tenantId, Uuid boundaryId,
            CancellationToken ct = default) => ValueTask.FromResult(current);

        public ValueTask<BoundaryVersionView?> GetVersionAsync(Uuid tenantId, Uuid boundaryId,
            Uuid versionId, CancellationToken ct = default) => ValueTask.FromResult(
            historical?.BoundaryId == boundaryId && historical.VersionId == versionId
                ? historical
                : null);

        public ValueTask<Page<BoundaryView>> ListProgramAsync(Uuid tenantId, Uuid programId,
            int limit, string? cursor, CancellationToken ct = default) => throw new NotSupportedException();

        public ValueTask<Page<BoundaryVersionView>?> ListVersionsAsync(Uuid tenantId,
            Uuid boundaryId, int limit, string? cursor, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public ValueTask<BoundaryVersionView?> GetEffectiveVersionAsync(Uuid tenantId,
            Uuid boundaryId, DateOnly effectiveOn, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public ValueTask<BoundaryDecisionView?> GetDecisionAsync(Uuid tenantId,
            Uuid boundaryId, Uuid decisionId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public ValueTask<Page<BoundaryDecisionView>?> ListDecisionsAsync(Uuid tenantId,
            Uuid boundaryId, int limit, string? cursor, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
            CancellationToken ct = default) => throw new NotSupportedException();
    }

}
