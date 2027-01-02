using Badger.Features.Boundaries.Projections;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Contracts;
using Badger.Features.Boundaries.Readers;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Boundaries.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Independence.Services;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Boundaries.Aggregates;
using Badger.Features.Boundaries.Commands;
using Badger.Features.Boundaries.Events;
using Badger.Features.Boundaries.Models;
using Badger.Features.Boundaries.Queries;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.Boundaries.Tests;

[Trait("Category", "CassieIntegration")]
public sealed class CassieBoundaryDirectoryTests
{
    [Fact]
    public async Task ShouldProjectWaiverEvidenceGivenBoundaryReview()
    {
        // Arrange
        await using var native = new BoundaryProjectionScenario();
        var tenantId = Uuid.CreateVersion4();
        var boundaryId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var draftId = Uuid.CreateVersion5(boundaryId, "draft-1");
        var reviewer = Uuid.CreateVersion4();
        var now = new DateTimeOffset(2026, 9, 19, 12, 0, 0, TimeSpan.Zero);
        var rules = new BoundaryRules(tenantId, boundaryId);
        Assert.True(rules.Create(programId, draftId, new BoundaryContent("Scope", "readiness", ["security"], []),
            reviewer, "Author", now).IsSuccess);
        var waiver = new SeparationOfDutiesWaiver(tenantId, Uuid.CreateVersion4());
        Assert.Null(waiver.Record(new SeparationOfDutiesWaiverScope("boundary", boundaryId, draftId, 1,
            SeparationOfDutiesActions.Review), reviewer, Uuid.CreateVersion4(), "Requester", "Exact independent exception",
            now.AddMinutes(-2), now.AddHours(1)));
        Assert.Null(waiver.Approve(Uuid.CreateVersion4(), "Independent approver", now.AddMinutes(-1)));
        await native.Writer.SaveAsync(waiver, new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);
        var resolver = new SeparationOfDutiesWaiverProofResolver(native.Reader, new EventStoreSourceFactResolver(native.Events));
        var proof = await resolver.ResolveAsync(new SeparationOfDutiesWaiverProofScope(tenantId, waiver.Id, reviewer,
            reviewer, SeparationOfDutiesActions.Review, "boundary", boundaryId, draftId, 1), now.AddMinutes(1), CancellationToken.None);
        Assert.True(proof.IsSuccess, proof.Error?.Message);
        Assert.Null(rules.Review(draftId, 1, Uuid.CreateVersion4(), "accept", "Self-reviewed under approved waiver.",
            reviewer, "Reviewer", now.AddMinutes(1), proof.Value));
        var facts = await native.PublishAsync(rules);
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieBoundarySchema.Statements, ct: TestContext.Current.CancellationToken);
        await using var directory = new CassieBoundaryDirectory(database.Database, native.Boundaries);

        // Act
        await native.ProjectAsync(directory, directory.ApplyAsync, CassieBoundaryDirectory.ProjectorName, tenantId, facts);

        // Assert
        var decision = await directory.GetDecisionAsync(tenantId, boundaryId,
            (await directory.GetAsync(tenantId, boundaryId, TestContext.Current.CancellationToken))!.LatestDecision!.DecisionId,
            TestContext.Current.CancellationToken);
        Assert.Equal(waiver.Id, decision?.SeparationOfDutiesWaiverId);
        Assert.True(decision?.SeparationOfDutiesWaived);
    }

    [Fact]
    public async Task ShouldWaitForExactProjectedRevisionGivenImpactPreview()
    {
        // Arrange
        await using var native = new BoundaryProjectionScenario();
        var tenantId = Uuid.CreateVersion4();
        var boundaryId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var draftId = Uuid.CreateVersion5(boundaryId, "draft-1");
        var authorId = Uuid.CreateVersion4();
        var now = new DateTimeOffset(2026, 9, 19, 12, 0, 0, TimeSpan.Zero);
        var content = new BoundaryContent("Initial", "readiness", ["security"], []);
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieBoundarySchema.Statements, ct: TestContext.Current.CancellationToken);
        await using var directory = new CassieBoundaryDirectory(database.Database, native.Boundaries);
        var impact = new BoundaryImpactService(directory, native.Boundaries,
            [new ProgramBoundaryImpactContributor()]);
        var identity = new CheckpointIdentity(CassieBoundaryDirectory.ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString()));

        await using (var batch = await directory.BeginAsync(
                         new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await PublishAndProjectAsync(native, directory, new BoundaryDraftCreatedContent(tenantId, boundaryId,
                programId, draftId, content, authorId, "Author", now));
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        var requested = new PreviewBoundaryImpact(tenantId, boundaryId, draftId, 2);

        // Act
        var lagged = await impact.PreviewAsync(requested, CancellationToken.None);

        // Assert
        Assert.False(lagged.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, lagged.Error.Kind);

        await using (var batch = await directory.BeginAsync(
                         new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await PublishAndProjectAsync(native, directory, new BoundaryDraftRevisedContent(tenantId, boundaryId,
                draftId, 2, content with { Statement = "Revised" }, authorId,
                "Author", now.AddMinutes(1)));
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        var caughtUp = await impact.PreviewAsync(requested, CancellationToken.None);
        Assert.True(caughtUp.IsSuccess);
        Assert.True(caughtUp.Value.Complete);
        Assert.Contains(caughtUp.Value.Changes, change =>
            change.Field == "statement" && change.ProposedValue == "Revised");
    }

    [Fact]
    public async Task ShouldRollBackAndRetryGivenFailedProjectionBatch()
    {
        // Arrange
        await using var native = new BoundaryProjectionScenario();
        var tenantId = Uuid.CreateVersion4();
        var boundaryId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var draftId = Uuid.CreateVersion5(boundaryId, "draft-1");
        var authorId = Uuid.CreateVersion4();
        var now = new DateTimeOffset(2026, 9, 19, 12, 0, 0, TimeSpan.Zero);
        var content = new BoundaryContent("Original", "readiness", ["security"], []);
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieBoundarySchema.Statements, ct: TestContext.Current.CancellationToken);
        await using var directory = new CassieBoundaryDirectory(database.Database, native.Boundaries);

        // Act
        var identity = new CheckpointIdentity(CassieBoundaryDirectory.ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString()));


        // Assert
        await using (var batch = await directory.BeginAsync(
                         new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await PublishAndProjectAsync(native, directory, new BoundaryDraftCreatedContent(tenantId, boundaryId,
                programId, draftId, content, authorId, "Author", now));
            var malformedRules = await native.Boundaries.RulesAsync(tenantId, boundaryId, TestContext.Current.CancellationToken);
            var validRevision = new BoundaryDraftRevisedContent(tenantId, boundaryId, draftId, 2,
                content with { Statement = "Revised" }, authorId, "Author", now.AddMinutes(1));
            var root = await FreezeProjectionAsync(native, malformedRules, validRevision, 2);
            var malformed = Assert.IsType<BoundaryDraftRevised>(root) with { DraftVersionId = Uuid.CreateVersion4() };
            await Assert.ThrowsAsync<InvalidOperationException>(async () => await directory.ApplyAsync(malformed, TestContext.Current.CancellationToken));
        }

        Assert.Null(await directory.GetAsync(tenantId, boundaryId, TestContext.Current.CancellationToken));

        await using (var retry = await directory.BeginAsync(
                         new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await PublishAndProjectAsync(native, directory, new BoundaryDraftCreatedContent(tenantId, boundaryId,
                programId, draftId, content, authorId, "Author", now));
            await PublishAndProjectAsync(native, directory, new BoundaryDraftRevisedContent(tenantId, boundaryId,
                draftId, 2, content with { Statement = "Revised" }, authorId,
                "Author", now.AddMinutes(1)));
            await retry.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        Assert.Equal("Revised", (await directory.GetAsync(tenantId, boundaryId, TestContext.Current.CancellationToken))?
            .Draft?.Content.Statement);
    }

    [Fact]
    public async Task ShouldRemoveCurrentDraftGivenDiscardOfNeverReviewedVersion()
    {
        // Arrange
        await using var native = new BoundaryProjectionScenario();
        var tenantId = Uuid.CreateVersion4();
        var boundaryId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var draftId = Uuid.CreateVersion5(boundaryId, "draft-1");
        var authorId = Uuid.CreateVersion4();
        var now = new DateTimeOffset(2026, 9, 19, 12, 0, 0, TimeSpan.Zero);
        var content = new BoundaryContent("Unused", "readiness", ["security"], []);
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieBoundarySchema.Statements, ct: TestContext.Current.CancellationToken);
        await using var directory = new CassieBoundaryDirectory(database.Database, native.Boundaries);
        var identity = new CheckpointIdentity(CassieBoundaryDirectory.ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString()));

        // Act
        await using (var batch = await directory.BeginAsync(
                         new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await PublishAndProjectAsync(native, directory, new BoundaryDraftCreatedContent(tenantId, boundaryId,
                programId, draftId, content, authorId, "Author", now));
            await PublishAndProjectAsync(native, directory, new BoundaryDraftDiscardedContent(tenantId, boundaryId,
                draftId, 1, authorId, "Author", "Wrong scope", now.AddMinutes(1)));
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        // Assert
        Assert.Null(await directory.GetAsync(tenantId, boundaryId, TestContext.Current.CancellationToken));
        Assert.Empty((await directory.ListProgramAsync(tenantId, programId, 20, null, TestContext.Current.CancellationToken)).Items);
    }

    [Fact]
    public async Task ShouldShowNextDraftGivenSuccessorOfDiscardedNeverApprovedVersion()
    {
        // Arrange
        await using var native = new BoundaryProjectionScenario();
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var draftId = Uuid.CreateVersion5(programId, "draft-1");
        var nextId = native.NewSuccessorVersion();
        var authorId = Uuid.CreateVersion4();
        var now = new DateTimeOffset(2026, 9, 19, 12, 0, 0, TimeSpan.Zero);
        var content = new BoundaryContent("Corrected", "readiness", ["security"], []);
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieBoundarySchema.Statements, ct: TestContext.Current.CancellationToken);
        await using var directory = new CassieBoundaryDirectory(database.Database, native.Boundaries);
        var identity = new CheckpointIdentity(CassieBoundaryDirectory.ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString()));

        // Act
        await using (var batch = await directory.BeginAsync(
                         new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await PublishAndProjectAsync(native, directory, new BoundaryDraftCreatedContent(tenantId, programId,
                programId, draftId, content, authorId, "Author", now));
            await PublishAndProjectAsync(native, directory, new BoundaryDraftDiscardedContent(tenantId, programId,
                draftId, 1, authorId, "Author", "Wrong scope", now.AddMinutes(1)));
            await PublishAndProjectAsync(native, directory, new BoundarySuccessorProposedContent(tenantId, programId,
                nextId, Uuid.Empty, content, authorId, "Author", now.AddMinutes(2)));
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        var boundary = await directory.GetAsync(tenantId, programId, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(nextId, boundary?.Draft?.VersionId);
        Assert.Single((await directory.ListProgramAsync(tenantId, programId, 20, null, TestContext.Current.CancellationToken)).Items);
    }

    [Fact]
    public async Task ShouldPreserveEffectiveHistoryGivenApprovedSuccessor()
    {
        // Arrange
        await using var native = new BoundaryProjectionScenario();
        var tenantId = Uuid.CreateVersion4();
        var boundaryId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var originalId = Uuid.CreateVersion5(boundaryId, "draft-1");
        var successorId = native.NewSuccessorVersion();
        var authorId = Uuid.CreateVersion4();
        var reviewerId = Uuid.CreateVersion4();
        var reviewId = Uuid.CreateVersion4();
        var approvalId = Uuid.CreateVersion4();
        var nextReviewId = Uuid.CreateVersion4();
        var nextApprovalId = Uuid.CreateVersion4();
        var now = new DateTimeOffset(2026, 9, 19, 12, 0, 0, TimeSpan.Zero);
        var original = new BoundaryContent("Original scope", "readiness", ["security"],
            [new BoundaryScopeEntry(Uuid.CreateVersion4(), "inclusion", "service",
                "Service A", null, "Compliance lead", "Core service", true)]);
        var successor = original with { Statement = "Scope with provider B" };
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieBoundarySchema.Statements, ct: TestContext.Current.CancellationToken);
        await using var directory = new CassieBoundaryDirectory(database.Database, native.Boundaries);
        var identity = new CheckpointIdentity(CassieBoundaryDirectory.ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString()));


        // Act
        await using (var batch = await directory.BeginAsync(
                         new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await PublishAndProjectAsync(native, directory, new BoundaryDraftCreatedContent(tenantId, boundaryId,
                programId, originalId, original, authorId, "Author", now));
            await PublishAndProjectAsync(native, directory, new BoundaryReviewedContent(tenantId, boundaryId,
                originalId, 1, reviewId, "accept", reviewerId,
                "Reviewer", "Reviewed", now.AddMinutes(1)));
            await PublishAndProjectAsync(native, directory, new BoundaryApprovedContent(tenantId, boundaryId,
                originalId, 1, approvalId, reviewId, reviewerId, "Reviewer",
                "Approved", new DateOnly(2027, 1, 1), now.AddMinutes(2), "digest-1"));
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        var predecessorBefore = await directory.GetVersionAsync(tenantId, boundaryId,
            originalId, TestContext.Current.CancellationToken);
        var predecessorHash = SnapshotContentIdentity.ApprovedBoundaryVersion(
            Assert.IsType<BoundaryVersionView>(predecessorBefore));

        await using (var batch = await directory.BeginAsync(
                         new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await PublishAndProjectAsync(native, directory, new BoundarySuccessorProposedContent(tenantId, boundaryId,
                successorId, originalId, successor, authorId, "Author", now.AddDays(1)));
            await PublishAndProjectAsync(native, directory, new BoundaryReviewedContent(tenantId, boundaryId,
                successorId, 1, nextReviewId, "accept", reviewerId,
                "Reviewer", "Reviewed", now.AddDays(1).AddMinutes(1)));
            await PublishAndProjectAsync(native, directory, new BoundaryApprovedContent(tenantId, boundaryId,
                successorId, 1, nextApprovalId, nextReviewId, reviewerId, "Reviewer",
                "Approved", new DateOnly(2027, 2, 1), now.AddDays(1).AddMinutes(2), "digest-2"));
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        // Assert
        Assert.Null(await directory.GetEffectiveVersionAsync(tenantId, boundaryId,
            new DateOnly(2026, 12, 31), TestContext.Current.CancellationToken));
        Assert.Equal(originalId, (await directory.GetEffectiveVersionAsync(tenantId,
            boundaryId, new DateOnly(2027, 1, 31), TestContext.Current.CancellationToken))?.VersionId);
        Assert.Equal(successorId, (await directory.GetEffectiveVersionAsync(tenantId,
            boundaryId, new DateOnly(2027, 2, 1), TestContext.Current.CancellationToken))?.VersionId);
        Assert.Equal(successorId, (await directory.GetEffectiveVersionAsync(tenantId,
            boundaryId, new DateOnly(2028, 1, 1), TestContext.Current.CancellationToken))?.VersionId);
        Assert.Equal(successorId, (await directory.GetEffectiveVersionAsync(tenantId,
            boundaryId, DateOnly.MaxValue, TestContext.Current.CancellationToken))?.VersionId);
        var predecessorAfter = await directory.GetVersionAsync(tenantId, boundaryId,
            originalId, TestContext.Current.CancellationToken);
        Assert.Equal(predecessorHash, SnapshotContentIdentity.ApprovedBoundaryVersion(
            Assert.IsType<BoundaryVersionView>(predecessorAfter)));
        Assert.Equal([originalId, successorId],
            (await directory.ListVersionsAsync(tenantId, boundaryId, 20, null, TestContext.Current.CancellationToken))?
            .Items.Select(item => item.VersionId));
        Assert.Equal("digest-1", (await directory.GetDecisionAsync(tenantId,
            boundaryId, approvalId, TestContext.Current.CancellationToken))?.ImpactDigest);
        Assert.Equal(reviewId, (await directory.GetDecisionAsync(tenantId,
            boundaryId, approvalId, TestContext.Current.CancellationToken))?.ReliesOnDecisionId);
        Assert.Null(await directory.GetVersionAsync(Uuid.CreateVersion4(),
            boundaryId, originalId, TestContext.Current.CancellationToken));
        Assert.Null(await directory.GetDecisionAsync(Uuid.CreateVersion4(),
            boundaryId, approvalId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldRejectOverlappingEffectiveDateGivenReplayedSuccessor()
    {
        // Arrange
        await using var native = new BoundaryProjectionScenario();
        var tenantId = Uuid.CreateVersion4();
        var boundaryId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var originalId = Uuid.CreateVersion5(boundaryId, "draft-1");
        var successorId = native.NewSuccessorVersion();
        var authorId = Uuid.CreateVersion4();
        var reviewerId = Uuid.CreateVersion4();
        var originalReviewId = Uuid.CreateVersion4();
        var successorReviewId = Uuid.CreateVersion4();
        var now = new DateTimeOffset(2026, 9, 19, 12, 0, 0, TimeSpan.Zero);
        var content = new BoundaryContent("Original scope", "readiness", ["security"], []);
        var effectiveFrom = new DateOnly(2027, 1, 1);
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieBoundarySchema.Statements, ct: TestContext.Current.CancellationToken);
        await using var directory = new CassieBoundaryDirectory(database.Database, native.Boundaries);
        var identity = new CheckpointIdentity(CassieBoundaryDirectory.ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString()));
        var originalCheckpoint = new ProjectionCheckpoint(new EventCursor("original-approved"));
        await using (var first = await directory.BeginAsync(
                         new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await PublishAndProjectAsync(native, directory, new BoundaryDraftCreatedContent(tenantId, boundaryId,
                programId, originalId, content, authorId, "Author", now));
            await PublishAndProjectAsync(native, directory, new BoundaryReviewedContent(tenantId, boundaryId,
                originalId, 1, originalReviewId, "accept", reviewerId, "Reviewer",
                "Reviewed", now));
            await PublishAndProjectAsync(native, directory, new BoundaryApprovedContent(tenantId, boundaryId,
                originalId, 1, Uuid.CreateVersion4(), originalReviewId, reviewerId,
                "Reviewer", "Approved", effectiveFrom, now, "digest"));
            await first.CommitAsync(originalCheckpoint, TestContext.Current.CancellationToken);
        }

        // Act: only the projection dependency receives the malformed replay; no invalid native owner is written.
        var replayRules = await native.Boundaries.RulesAsync(tenantId, boundaryId, TestContext.Current.CancellationToken);
        var replaySequence = (await native.ReadAsync(tenantId, boundaryId)).Count;
        await using (var successor = await directory.BeginAsync(
                         new ProjectionBatchContext(identity, originalCheckpoint), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(await FreezeProjectionAsync(native, replayRules,
                new BoundarySuccessorProposedContent(tenantId, boundaryId, successorId, originalId, content,
                    authorId, "Author", now), ++replaySequence), TestContext.Current.CancellationToken);
            await directory.ApplyAsync(await FreezeProjectionAsync(native, replayRules,
                new BoundaryReviewedContent(tenantId, boundaryId, successorId, 1, successorReviewId, "accept",
                    reviewerId, "Reviewer", "Reviewed", now), ++replaySequence), TestContext.Current.CancellationToken);
            await Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await directory.ApplyAsync(await FreezeProjectionAsync(native, replayRules,
                    new BoundaryApprovedContent(tenantId, boundaryId, successorId, 1, Uuid.CreateVersion4(), successorReviewId,
                        reviewerId, "Reviewer", "Approved", effectiveFrom, now, "digest"), ++replaySequence), TestContext.Current.CancellationToken));
        }

        // Assert
        var current = await directory.GetAsync(tenantId, boundaryId, TestContext.Current.CancellationToken);
        Assert.Equal(originalId, current?.LatestApprovedVersion?.VersionId);
        Assert.Null(current?.Draft);
        Assert.Null(await directory.GetDecisionAsync(tenantId, boundaryId,
            successorReviewId, TestContext.Current.CancellationToken));
        Assert.Null(await directory.GetVersionAsync(tenantId, boundaryId, successorId, TestContext.Current.CancellationToken));
        Assert.Equal(originalId, (await directory.GetEffectiveVersionAsync(tenantId,
            boundaryId, effectiveFrom, TestContext.Current.CancellationToken))?.VersionId);
        Assert.Equal(originalCheckpoint, await directory.LoadCheckpointAsync(identity, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldSelectEffectiveVersionGivenHistoryAcrossProjectionPages()
    {
        // Arrange
        await using var native = new BoundaryProjectionScenario();
        var tenantId = Uuid.CreateVersion4();
        var boundaryId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var authorId = Uuid.CreateVersion4();
        var reviewerId = Uuid.CreateVersion4();
        var firstDate = new DateOnly(2027, 1, 1);
        var now = new DateTimeOffset(2026, 9, 19, 12, 0, 0, TimeSpan.Zero);
        var content = new BoundaryContent("Scope", "readiness", ["security"], []);
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieBoundarySchema.Statements, ct: TestContext.Current.CancellationToken);
        await using var directory = new CassieBoundaryDirectory(database.Database, native.Boundaries);
        var identity = new CheckpointIdentity(CassieBoundaryDirectory.ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString()));
        var versionIds = new List<Uuid>();

        var rules = new BoundaryRules(tenantId, boundaryId);

        // Act
        await using (var batch = await directory.BeginAsync(
                         new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            Uuid? predecessorId = null;
            for (var index = 0; index < 201; index++)
            {
                var versionId = index == 0 ? Uuid.CreateVersion5(boundaryId, "draft-1") : native.NewSuccessorVersion();
                var reviewId = Uuid.CreateVersion4();
                versionIds.Add(versionId);
                if (predecessorId is { } prior)
                    Assert.Null(rules.ProposeSuccessor(prior, versionId, content, authorId, "Author", now,
                        commandId: native.SuccessorCommand(versionId)));
                else
                    Assert.True(rules.Create(programId, versionId, content, authorId, "Author", now).IsSuccess);
                Assert.Null(rules.Review(versionId, 1, reviewId, "accept", "Reviewed", reviewerId, "Reviewer", now));
                Assert.Null(rules.Approve(versionId, 1, Uuid.CreateVersion4(), reviewId, firstDate.AddDays(index),
                    "Approved", "digest", reviewerId, "Reviewer", now));
                foreach (var fact in await native.PublishAsync(rules))
                    await directory.ApplyAsync(fact, TestContext.Current.CancellationToken);
                predecessorId = versionId;
            }
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        var firstPage = await directory.ListVersionsAsync(tenantId, boundaryId, 200, null, TestContext.Current.CancellationToken);
        var nextPage = await directory.ListVersionsAsync(tenantId, boundaryId, 200,
            firstPage?.NextCursor, TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(await directory.GetEffectiveVersionAsync(tenantId, boundaryId,
            firstDate.AddDays(-1), TestContext.Current.CancellationToken));
        Assert.Equal(versionIds[199], (await directory.GetEffectiveVersionAsync(tenantId,
            boundaryId, firstDate.AddDays(199), TestContext.Current.CancellationToken))?.VersionId);
        Assert.Equal(versionIds[200], (await directory.GetEffectiveVersionAsync(tenantId,
            boundaryId, firstDate.AddDays(200), TestContext.Current.CancellationToken))?.VersionId);
        Assert.Equal(200, firstPage?.Items.Length);
        Assert.Single(Assert.IsType<Page<BoundaryVersionView>>(nextPage).Items);
    }
    static async Task<DomainEvent> FreezeProjectionAsync(BoundaryProjectionScenario native, BoundaryRules rules,
        IBoundaryMutationContent change, long sequence)
    {
        var data = Metadata(change);
        var owner = await native.Reader.HydrateAsync(new SystemBoundary(data.Tenant, data.Boundary), TestContext.Current.CancellationToken);
        var previousRevision = rules.Revision;
        rules.Apply(change);
        var command = change switch
        {
            BoundaryDraftCreatedContent => data.Boundary,
            BoundaryReviewedContent reviewed => reviewed.DecisionId,
            BoundaryApprovedContent approved => approved.ApprovalDecisionId,
            BoundarySuccessorProposedContent proposed => native.SuccessorCommand(proposed.DraftVersionId),
            _ => Uuid.CreateVersion4(),
        };
        ulong? gate = change switch
        {
            BoundaryDraftRevisedContent revised => (ulong)(revised.Revision - 1),
            BoundaryReviewedContent reviewed => (ulong)reviewed.Revision,
            BoundaryApprovedContent approved => (ulong)approved.Revision,
            BoundaryDraftDiscardedContent discarded => (ulong)discarded.Revision,
            BoundarySuccessorProposedContent => (ulong)previousRevision,
            _ => null,
        };
        var operation = OwnerProvenance.For(owner, command, data.Kind,
            ActorReference.ForMember(data.Member, data.Display), owner.Id.ToString(), gate, AuthoredIntentDigest.Compute(change), data.At);
        return await BoundarySeeds.FreezeAsync(native.Content, rules, [change], operation, sequence, TestContext.Current.CancellationToken);
    }

    static async Task PublishAndProjectAsync(BoundaryProjectionScenario native, CassieBoundaryDirectory directory,
        IBoundaryMutationContent change)
    {
        var data = Metadata(change);
        if (change is BoundaryDraftCreatedContent && (await native.ReadAsync(data.Tenant, data.Boundary)).Count > 0)
        {
            await directory.ApplyAsync((await native.ReadAsync(data.Tenant, data.Boundary))[0], TestContext.Current.CancellationToken);
            return;
        }
        var rules = await native.Boundaries.RulesAsync(data.Tenant, data.Boundary, TestContext.Current.CancellationToken);
        rules.Apply(change);
        var command = change switch
        {
            BoundaryDraftCreatedContent => data.Boundary,
            BoundaryReviewedContent reviewed => reviewed.DecisionId,
            BoundaryApprovedContent approved => approved.ApprovalDecisionId,
            BoundarySuccessorProposedContent proposed => native.SuccessorCommand(proposed.DraftVersionId),
            _ => Uuid.CreateVersion4(),
        };
        var fact = await native.PublishExplicitAsync(rules, change, data.Kind, command, data.Member, data.Display, data.At);
        await directory.ApplyAsync(fact, TestContext.Current.CancellationToken);
    }

    static (Uuid Tenant, Uuid Boundary, Uuid Member, string Display, DateTimeOffset At, string Kind) Metadata(
        IBoundaryMutationContent change) => change switch
        {
            BoundaryDraftCreatedContent item => (item.TenantId, item.BoundaryId, item.AuthorMemberId, item.AuthorDisplay, item.ChangedAt, nameof(CreateBoundary)),
            BoundaryDraftRevisedContent item => (item.TenantId, item.BoundaryId, item.AuthorMemberId, item.AuthorDisplay, item.ChangedAt, nameof(ReviseBoundaryDraft)),
            BoundaryReviewedContent item => (item.TenantId, item.BoundaryId, item.ActorMemberId, item.ActorDisplay, item.DecidedAt, nameof(ReviewBoundary)),
            BoundaryApprovedContent item => (item.TenantId, item.BoundaryId, item.ActorMemberId, item.ActorDisplay, item.DecidedAt, nameof(ApproveBoundary)),
            BoundarySuccessorProposedContent item => (item.TenantId, item.BoundaryId, item.AuthorMemberId, item.AuthorDisplay, item.ChangedAt, nameof(ProposeBoundarySuccessor)),
            BoundaryDraftDiscardedContent item => (item.TenantId, item.BoundaryId, item.ActorMemberId, item.ActorDisplay, item.DiscardedAt, nameof(DiscardBoundaryDraft)),
            _ => throw new InvalidOperationException("The directory fixture has another business change."),
        };
}
