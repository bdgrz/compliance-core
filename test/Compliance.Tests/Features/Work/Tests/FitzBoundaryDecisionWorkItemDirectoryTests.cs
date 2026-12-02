using Bdgrz.Compliance.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.AccessControl.Processes;
using Bdgrz.Compliance.Features.AccessControl.Rules;
using Bdgrz.Compliance.Features.AccessControl.Services;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.AuditPopulations.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Processes;
using Bdgrz.Compliance.Features.Boundaries.Contracts;
using Bdgrz.Compliance.Features.Boundaries.Rules;
using Bdgrz.Compliance.Features.ControlMappings.History;
using Bdgrz.Compliance.Features.Controls.Contracts;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.Incidents.Rules;
using Bdgrz.Compliance.Features.NativeOperations.History;
using Bdgrz.Compliance.Features.NativeOperations.Models;
using Bdgrz.Compliance.Features.Operations.History;
using Bdgrz.Compliance.Features.Operations.Services;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Programs.Readers;
using Bdgrz.Compliance.Features.Readiness.Rules;
using Bdgrz.Compliance.Features.Remediation.Processes;
using Bdgrz.Compliance.Features.Remediation.Rules;
using Bdgrz.Compliance.Features.Responsibilities.Models;
using Bdgrz.Compliance.Features.Retention.Models;
using Bdgrz.Compliance.Features.Risks.Models;
using Bdgrz.Compliance.Features.SourceFacts.Models;
using Bdgrz.Compliance.Features.SystemDescription.Projections;
using Bdgrz.Compliance.Features.Tenants.Models;
using Bdgrz.Compliance.Features.UserIdentities.Processes;
using Bdgrz.Compliance.Features.Work.Readers;
using Bdgrz.Compliance.Features.Work.Services;
using Bdgrz.Compliance.Tests.Features.AccessControl.Tests;
using Bdgrz.Compliance.Tests.Features.AccessReviews.Tests;
using Bdgrz.Compliance.Tests.Features.AdvisorCollaboration.Tests;
using Bdgrz.Compliance.Tests.Features.Applications.Tests;
using Bdgrz.Compliance.Tests.Features.AuditPackages.Tests;
using Bdgrz.Compliance.Tests.Features.AuditorRequests.Tests;
using Bdgrz.Compliance.Tests.Features.Boundaries.Tests;
using Bdgrz.Compliance.Tests.Features.Changes.Tests;
using Bdgrz.Compliance.Tests.Features.Commitments.Tests;
using Bdgrz.Compliance.Tests.Features.ControlMappings.Tests;
using Bdgrz.Compliance.Tests.Features.Controls.Tests;
using Bdgrz.Compliance.Tests.Features.Criteria.Tests;
using Bdgrz.Compliance.Tests.Features.Evaluations.Tests;
using Bdgrz.Compliance.Tests.Features.Evidence.Tests;
using Bdgrz.Compliance.Tests.Features.Examinations.Tests;
using Bdgrz.Compliance.Tests.Features.Exports.Tests;
using Bdgrz.Compliance.Tests.Features.Incidents.Tests;
using Bdgrz.Compliance.Tests.Features.MethodologyTemplates.Tests;
using Bdgrz.Compliance.Tests.Features.NativeOperations.Tests;
using Bdgrz.Compliance.Tests.Features.Operations.Tests;
using Bdgrz.Compliance.Tests.Features.Policies.Tests;
using Bdgrz.Compliance.Tests.Features.PolicyDistribution.Tests;
using Bdgrz.Compliance.Tests.Features.Programs.Tests;
using Bdgrz.Compliance.Tests.Features.Providers.Tests;
using Bdgrz.Compliance.Tests.Features.Readiness.Tests;
using Bdgrz.Compliance.Tests.Features.Remediation.Tests;
using Bdgrz.Compliance.Tests.Features.Risks.Tests;
using Bdgrz.Compliance.Tests.Features.Snapshots.Tests;
using Bdgrz.Compliance.Tests.Features.SourceFacts.Tests;
using Bdgrz.Compliance.Tests.Features.SystemDescription.Tests;
using Bdgrz.Compliance.Tests.Features.Tenants.Tests;
using Bdgrz.Compliance.Tests.Features.UserIdentities.Tests;
using Bdgrz.Compliance.Tests.Features.Workforce.Tests;
using Bdgrz.Compliance.Features.AccessControl.Events;
using Bdgrz.Compliance.Features.Boundaries.Events;
using Bdgrz.Compliance.Features.Boundaries.Models;
using Bdgrz.Compliance.Features.ControlMappings.Readers;
using Bdgrz.Compliance.Features.Controls.Readers;
using Bdgrz.Compliance.Features.Evaluations.Readers;
using Bdgrz.Compliance.Features.Evidence.Readers;
using Bdgrz.Compliance.Features.Operations.Readers;
using Bdgrz.Compliance.Features.Policies.Readers;
using Bdgrz.Compliance.Features.Providers.Aggregates;
using Bdgrz.Compliance.Features.Responsibilities.Commands;
using Bdgrz.Compliance.Features.Responsibilities.Events;
using Bdgrz.Compliance.Features.Risks.Readers;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
using Bdgrz.Compliance.Features.Boundaries.Readers;
using Bdgrz.Compliance.Features.Operations.Models;
namespace Bdgrz.Compliance.Tests.Features.Work.Tests;

public sealed class FitzBoundaryDecisionWorkItemDirectoryTests
{
    [Fact]
    public async Task ShouldReturnOneReviewGivenDuplicateReviewerAssignments()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var boundaryId = Uuid.CreateVersion4();
        var draftVersionId = Uuid.CreateVersion5(boundaryId, "draft-1");
        var now = DateTimeOffset.UtcNow;
        var changedAt = now.AddMinutes(-5);
        var content = Content();
        await ProgramManagementServices.SeedAsync(fixture.Provider,
            new BoundaryRules(fixture.TenantId, boundaryId), boundary =>
            {
                Assert.True(boundary.Create(fixture.ProgramId, draftVersionId, content,
                    fixture.LeadMemberId, "Lead", changedAt).IsSuccess);
                for (var assignment = 0; assignment < 2; assignment++)
                    Assert.Null(boundary.AssignResponsibility(new ResponsibilityScope("boundary",
                            boundaryId, draftVersionId, 1), Uuid.CreateVersion4(),
                        fixture.ReviewerMemberId, ResponsibilityType.AssignedReviewer,
                        fixture.LeadMemberId, "Lead", changedAt, changedAt, null, []));
                return Result.Success;
            });
        fixture.Boundaries.Add(new BoundaryView(fixture.TenantId, boundaryId, fixture.ProgramId,
            new BoundaryVersionView(fixture.TenantId, boundaryId, fixture.ProgramId,
                draftVersionId, 1, content, "draft", null, fixture.LeadMemberId, "Lead",
                changedAt), null, null, 1));
        await fixture.CatchUpBoundaryDirectoryAsync();

        var events = fixture.Provider.GetRequiredService<IDomainEventReader>();
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var sourceReader = sourceScope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var directory = new FitzBoundaryDecisionWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<BoundaryReader>());

        // Act
        var live = await BoundaryDecisionWork.LoadAsync(sourceScope.ServiceProvider.GetRequiredService<BoundaryReader>(), fixture.Boundaries,
            fixture.TenantId, fixture.ProgramId, now, null, CancellationToken.None);
        await ProjectAsync(directory, events, fixture.TenantId,
            new BoundaryDraftCreatedContent(fixture.TenantId, boundaryId, fixture.ProgramId,
                draftVersionId, content, fixture.LeadMemberId, "Lead", changedAt));
        var projected = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            now, DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);

        // Assert
        var liveItem = Assert.Single(live.Value);
        var projectedItem = Assert.Single(projected.Value);
        Assert.Equal(liveItem.WorkItemId, projectedItem.WorkItemId);
        Assert.Equal(fixture.ReviewerMemberId, projectedItem.Responsible.Id);
    }

    [Fact]
    public async Task ShouldProjectBoundaryDecisionLifecycleGivenAssignedDraftAndAcceptedReview()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        fixture.Permissions.Managers.Add(fixture.ReviewerMemberId);
        var boundaryId = Uuid.CreateVersion4();
        var draftVersionId = Uuid.CreateVersion5(boundaryId, "draft-1");
        var reviewerAssignmentId = Uuid.CreateVersion4();
        var approverAssignmentId = Uuid.CreateVersion4();
        var reviewDecisionId = Uuid.CreateVersion4();
        var now = DateTimeOffset.UtcNow.AddHours(-2);
        var content = Content();
        await ProgramManagementServices.SeedAsync(fixture.Provider,
            new BoundaryRules(fixture.TenantId, boundaryId), boundary =>
            {
                Assert.True(boundary.Create(fixture.ProgramId, draftVersionId, content,
                    fixture.LeadMemberId, "Lead", now).IsSuccess);
                Assert.Null(boundary.AssignResponsibility(new ResponsibilityScope("boundary",
                        boundaryId, draftVersionId, 1), reviewerAssignmentId,
                    fixture.ReviewerMemberId, ResponsibilityType.AssignedReviewer,
                    fixture.LeadMemberId, "Lead", now, now.AddHours(1), now.AddHours(5), []));
                Assert.Null(boundary.AssignResponsibility(new ResponsibilityScope("boundary",
                        boundaryId, draftVersionId, 1), approverAssignmentId,
                    fixture.ApproverMemberId, ResponsibilityType.PolicyApprover,
                    fixture.LeadMemberId, "Lead", now, now, null, []));
                return Result.Success;
            });
        fixture.Boundaries.Add(new BoundaryView(fixture.TenantId, boundaryId, fixture.ProgramId,
            new BoundaryVersionView(fixture.TenantId, boundaryId, fixture.ProgramId,
                draftVersionId, 1, content, "draft", null, fixture.LeadMemberId, "Lead", now),
            null, null, 1));
        await fixture.CatchUpBoundaryDirectoryAsync();

        var events = fixture.Provider.GetRequiredService<IDomainEventReader>();
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = new FitzBoundaryDecisionWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<BoundaryReader>());
        var consistency = new WorkQueueReadConsistency(events, [directory]);
        var behind = await consistency.CaptureAsync(fixture.TenantId, CancellationToken.None);

        // Act
        await ProjectAsync(directory, events, fixture.TenantId,
            new BoundaryDraftCreatedContent(fixture.TenantId, boundaryId, fixture.ProgramId,
                draftVersionId, content, fixture.LeadMemberId, "Lead", now));
        var caughtUp = await consistency.CaptureAsync(fixture.TenantId, CancellationToken.None);
        var beforeReviewer = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            now.AddHours(1).AddTicks(-1), DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);
        var review = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            now.AddHours(1), DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);
        var foreignProgram = await directory.LoadProgramAsync(fixture.TenantId,
            Uuid.CreateVersion4(), now.AddHours(1), DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);
        var foreignTenant = await directory.LoadProgramAsync(Uuid.CreateVersion4(),
            fixture.ProgramId, now.AddHours(1), DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);
        await using var queueScope = fixture.Provider.CreateAsyncScope();
        var queueReader = new WorkQueueReader(
            queueScope.ServiceProvider.GetRequiredService<IAggregateReader>(), queueScope.ServiceProvider.GetRequiredService<WorkAssignmentReader>(), queueScope.ServiceProvider.GetRequiredService<ControlReader>(), queueScope.ServiceProvider.GetRequiredService<PolicyReader>(),
            queueScope.ServiceProvider.GetRequiredService<OperatingAuthority>(), TimeProvider.System,
            consistency, boundaries: fixture.Boundaries, accountableWorkItems: [directory],
            operatingReader: queueScope.ServiceProvider.GetRequiredService<ControlOperationsReader>(),
            mappingReader: queueScope.ServiceProvider.GetRequiredService<ControlMappingReader>(),
            applicabilityReader: queueScope.ServiceProvider.GetRequiredService<ApplicabilityReader>(),
            evaluationReader: queueScope.ServiceProvider.GetRequiredService<ControlEvaluationReader>(),
            riskGovernance: queueScope.ServiceProvider.GetRequiredService<Bdgrz.Compliance.Features.Risks.Readers.RiskGovernanceReader>(),
            evidenceRequests: queueScope.ServiceProvider.GetRequiredService<Bdgrz.Compliance.Features.Evidence.Readers.EvidenceRequestReader>());
        var queueResult = await queueReader.ReadAsync(fixture.TenantId, fixture.ProgramId,
            new OperationsActor(fixture.ReviewerUserId, fixture.ReviewerMemberId, "Reviewer"), 30,
            CancellationToken.None);

        await ProgramManagementServices.SeedAsync(fixture.Provider,
            new BoundaryRules(fixture.TenantId, boundaryId), boundary =>
            {
                Assert.Null(boundary.Review(draftVersionId, 1, reviewDecisionId, "accept",
                    "Reviewed independently.", fixture.ReviewerMemberId, "Reviewer",
                    now.AddHours(2)));
                return Result.Success;
            });
        await ProjectAsync(directory, events, fixture.TenantId,
            new BoundaryReviewedContent(fixture.TenantId, boundaryId, draftVersionId, 1,
                reviewDecisionId, "accept", fixture.ReviewerMemberId, "Reviewer",
                "Reviewed independently.", now.AddHours(2)));
        var approval = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            now.AddHours(2), DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);

        var approvalDecisionId = Uuid.CreateVersion4();
        await ProgramManagementServices.SeedAsync(fixture.Provider,
            new BoundaryRules(fixture.TenantId, boundaryId), boundary =>
            {
                Assert.Null(boundary.Approve(draftVersionId, 1, approvalDecisionId,
                    reviewDecisionId, fixture.Today.AddDays(1), "Approved.", "impact-digest",
                    fixture.ApproverMemberId, "Approver", now.AddHours(3)));
                return Result.Success;
            });
        await ProjectAsync(directory, events, fixture.TenantId,
            new BoundaryApprovedContent(fixture.TenantId, boundaryId, draftVersionId, 1,
                approvalDecisionId, reviewDecisionId, fixture.ApproverMemberId, "Approver",
                "Approved.", fixture.Today.AddDays(1), now.AddHours(3), "impact-digest"));
        var completed = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            now.AddHours(3), DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);

        var successorCommandId = Uuid.CreateVersion4();
        var successorDraftVersionId = Uuid.CreateVersion5(successorCommandId, "draft");
        var successorAt = now.AddHours(4);
        var successorContent = Content("Successor SOC 2 system boundary");
        await ProgramManagementServices.SeedAsync(fixture.Provider,
            new BoundaryRules(fixture.TenantId, boundaryId), boundary =>
            {
                Assert.Null(boundary.ProposeSuccessor(draftVersionId, successorDraftVersionId,
                    successorContent, fixture.LeadMemberId, "Lead", successorAt, successorCommandId));
                Assert.Null(boundary.AssignResponsibility(new ResponsibilityScope("boundary",
                        boundaryId, successorDraftVersionId, 1), Uuid.CreateVersion4(),
                    fixture.ReviewerMemberId, ResponsibilityType.AssignedReviewer,
                    fixture.LeadMemberId, "Lead", successorAt, successorAt, null, []));
                return Result.Success;
            });
        await ProjectAsync(directory, events, fixture.TenantId,
            new BoundarySuccessorProposedContent(fixture.TenantId, boundaryId,
                successorDraftVersionId, draftVersionId, successorContent,
                fixture.LeadMemberId, "Lead", successorAt));
        var successor = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            successorAt, DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.False(behind.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, behind.Error.Kind);
        Assert.True(behind.Error.IsTransient);
        Assert.True(caughtUp.IsSuccess);
        Assert.Empty(beforeReviewer.Value);
        Assert.Empty(foreignProgram.Value);
        Assert.Empty(foreignTenant.Value);
        var reviewItem = Assert.Single(review.Value);
        Assert.Equal("boundary_review", reviewItem.Kind);
        Assert.Equal(fixture.ReviewerMemberId, reviewItem.Responsible.Id);
        Assert.Equal(draftVersionId, reviewItem.SourceId);
        Assert.Equal(now, reviewItem.CreatedAt);
        Assert.True(queueResult.IsSuccess);
        Assert.Single(queueResult.Value.Entries,
            entry => entry.Item.Kind == "boundary_review");
        Assert.Equal("boundary_approval", Assert.Single(approval.Value).Kind);
        Assert.Equal(fixture.ApproverMemberId, Assert.Single(approval.Value).Responsible.Id);
        Assert.Empty(completed.Value);
        var successorItem = Assert.Single(successor.Value);
        Assert.Equal("boundary_review", successorItem.Kind);
        Assert.Equal(successorDraftVersionId, successorItem.SourceId);
        Assert.Equal(successorAt, successorItem.CreatedAt);
        Assert.Equal(4, await directory.LoadRevisionAsync(fixture.TenantId, ct: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldReopenReviewForRevisedDraftGivenChangesRequestedDecision()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var boundaryId = Uuid.CreateVersion4();
        var draftVersionId = Uuid.CreateVersion5(boundaryId, "draft-1");
        var now = DateTimeOffset.UtcNow.AddMinutes(-5);
        var content = Content();
        await ProgramManagementServices.SeedAsync(fixture.Provider,
            new BoundaryRules(fixture.TenantId, boundaryId), boundary =>
            {
                Assert.True(boundary.Create(fixture.ProgramId, draftVersionId, content,
                    fixture.LeadMemberId, "Lead", now).IsSuccess);
                Assert.Null(boundary.AssignResponsibility(new ResponsibilityScope("boundary",
                        boundaryId, draftVersionId, 1), Uuid.CreateVersion4(),
                    fixture.ReviewerMemberId, ResponsibilityType.AssignedReviewer,
                    fixture.LeadMemberId, "Lead", now, now, null, []));
                return Result.Success;
            });

        var events = fixture.Provider.GetRequiredService<IDomainEventReader>();
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = new FitzBoundaryDecisionWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<BoundaryReader>());
        await ProjectAsync(directory, events, fixture.TenantId,
            new BoundaryDraftCreatedContent(fixture.TenantId, boundaryId, fixture.ProgramId,
                draftVersionId, content, fixture.LeadMemberId, "Lead", now));
        var original = Assert.Single((await directory.LoadProgramAsync(fixture.TenantId,
            fixture.ProgramId, now, DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken)).Value);

        // Act
        var reviewDecisionId = Uuid.CreateVersion4();
        var requestedAt = now.AddMinutes(1);
        await ProgramManagementServices.SeedAsync(fixture.Provider,
            new BoundaryRules(fixture.TenantId, boundaryId), boundary =>
            {
                Assert.Null(boundary.Review(draftVersionId, 1, reviewDecisionId,
                    "request_changes", "Clarify the service boundary.", fixture.ReviewerMemberId,
                    "Reviewer", requestedAt));
                return Result.Success;
            });
        await ProjectAsync(directory, events, fixture.TenantId,
            new BoundaryReviewedContent(fixture.TenantId, boundaryId, draftVersionId, 1,
                reviewDecisionId, "request_changes", fixture.ReviewerMemberId, "Reviewer",
                "Clarify the service boundary.", requestedAt));
        var afterChangesRequested = await directory.LoadProgramAsync(fixture.TenantId,
            fixture.ProgramId, requestedAt, DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);

        var revisedContent = Content("Updated SOC 2 system boundary");
        var revisedAt = requestedAt.AddMinutes(1);
        var revisedVersionRevision = 2L;
        await ProgramManagementServices.SeedAsync(fixture.Provider,
            new BoundaryRules(fixture.TenantId, boundaryId), boundary =>
            {
                Assert.Null(boundary.Revise(draftVersionId, 1, revisedContent,
                    fixture.LeadMemberId, "Lead", revisedAt));
                Assert.Null(boundary.AssignResponsibility(new ResponsibilityScope("boundary",
                        boundaryId, draftVersionId, revisedVersionRevision), Uuid.CreateVersion4(),
                    fixture.ReviewerMemberId, ResponsibilityType.AssignedReviewer,
                    fixture.LeadMemberId, "Lead", revisedAt, revisedAt, null, []));
                return Result.Success;
            });
        await ProjectAsync(directory, events, fixture.TenantId,
            new BoundaryDraftRevisedContent(fixture.TenantId, boundaryId, draftVersionId,
                revisedVersionRevision, revisedContent, fixture.LeadMemberId, "Lead", revisedAt));
        var revised = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            revisedAt, DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(afterChangesRequested.Value);
        var reopened = Assert.Single(revised.Value);
        Assert.Equal("boundary_review", reopened.Kind);
        Assert.NotEqual(original.WorkItemId, reopened.WorkItemId);
        Assert.Contains("revision 2", reopened.Reason, StringComparison.Ordinal);
        Assert.Equal(revisedAt, reopened.CreatedAt);
    }

    [Fact]
    public async Task ShouldApplyEffectiveAndRevokedTimesAtReadGivenBoundaryResponsibilityChanges()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var boundaryId = Uuid.CreateVersion4();
        var draftVersionId = Uuid.CreateVersion5(boundaryId, "draft-1");
        var assignmentId = Uuid.CreateVersion4();
        var now = At(fixture.Today).AddHours(8);
        var effectiveFrom = now.AddHours(1);
        var revokedAt = now.AddHours(3);
        var content = Content();
        await ProgramManagementServices.SeedAsync(fixture.Provider,
            new BoundaryRules(fixture.TenantId, boundaryId), boundary =>
            {
                Assert.True(boundary.Create(fixture.ProgramId, draftVersionId, content,
                    fixture.LeadMemberId, "Lead", now).IsSuccess);
                Assert.Null(boundary.AssignResponsibility(new ResponsibilityScope("boundary",
                        boundaryId, draftVersionId, 1), assignmentId,
                    fixture.ReviewerMemberId, ResponsibilityType.AssignedReviewer,
                    fixture.LeadMemberId, "Lead", now, effectiveFrom, null, []));
                return Result.Success;
            });

        var events = fixture.Provider.GetRequiredService<IDomainEventReader>();
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = new FitzBoundaryDecisionWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<BoundaryReader>());

        // Act
        await ProjectAsync(directory, events, fixture.TenantId,
            new BoundaryDraftCreatedContent(fixture.TenantId, boundaryId, fixture.ProgramId,
                draftVersionId, content, fixture.LeadMemberId, "Lead", now));
        var beforeStart = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            effectiveFrom.AddTicks(-1), DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);
        var atStart = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            effectiveFrom, DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);
        await ProgramManagementServices.SeedAsync(fixture.Provider,
            new BoundaryRules(fixture.TenantId, boundaryId), boundary =>
            {
                Assert.Null(boundary.RevokeResponsibility(new ResponsibilityScope("boundary",
                        boundaryId, draftVersionId, 1), assignmentId, fixture.LeadMemberId,
                    "Lead", revokedAt, "Responsibility ended."));
                return Result.Success;
            });
        await ProjectAsync(directory, events, fixture.TenantId,
            new ResponsibilityRevoked(fixture.TenantId, assignmentId,
                new ResponsibilityScope("boundary", boundaryId, draftVersionId, 1),
                fixture.LeadMemberId, revokedAt, "Responsibility ended.", "Lead"));
        var beforeRevocation = await directory.LoadProgramAsync(fixture.TenantId,
            fixture.ProgramId, revokedAt.AddTicks(-1), DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);
        var atRevocation = await directory.LoadProgramAsync(fixture.TenantId,
            fixture.ProgramId, revokedAt, DateOnly.MaxValue, null, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(beforeStart.Value);
        Assert.Equal(fixture.ReviewerMemberId, Assert.Single(atStart.Value).Responsible.Id);
        Assert.Equal(fixture.ReviewerMemberId,
            Assert.Single(beforeRevocation.Value).Responsible.Id);
        Assert.Empty(atRevocation.Value);
    }

    static async Task ProjectAsync(FitzBoundaryDecisionWorkItemDirectory directory,
        IDomainEventReader events, Uuid tenantId, IBoundaryMutationContent requested)
    {
        var pattern = EventStreamPattern.ForPattern(tenantId.ToString(), "boundaries");
        var identity = new CheckpointIdentity(FitzBoundaryDecisionWorkItemDirectory.ProjectorName,
            pattern);
        var current = await directory.LoadCheckpointAsync(tenantId);
        var source = await ReadBoundaryCheckpointAsync(events, tenantId);
        await using var batch = await directory.BeginAsync(new ProjectionBatchContext(identity,
            current));
        var matches = new List<DomainEvent>();
        await foreach (var record in events.ReadAsync(pattern, EventCursor.Start, CancellationToken.None))
        {
            var selected = (requested, record.Event) switch
            {
                (BoundaryDraftCreatedContent expected, BoundaryDraftCreated actual) => expected.BoundaryId == actual.BoundaryId,
                (BoundaryDraftRevisedContent expected, BoundaryDraftRevised actual) => expected.BoundaryId == actual.BoundaryId && expected.DraftVersionId == actual.DraftVersionId && expected.Revision == actual.Revision,
                (BoundaryDraftDiscardedContent expected, BoundaryDraftDiscarded actual) => expected.BoundaryId == actual.BoundaryId && expected.DraftVersionId == actual.DraftVersionId,
                (BoundaryReviewedContent expected, BoundaryReviewed actual) => expected.DecisionId == actual.DecisionId,
                (BoundaryApprovedContent expected, BoundaryApproved actual) => expected.ApprovalDecisionId == actual.ApprovalDecisionId,
                (BoundarySuccessorProposedContent expected, BoundarySuccessorProposed actual) => expected.DraftVersionId == actual.DraftVersionId,
                (ResponsibilityAssigned expected, ResponsibilityAssigned actual) => expected.AssignmentId == actual.AssignmentId,
                (ResponsibilityRevoked expected, ResponsibilityRevoked actual) => expected.AssignmentId == actual.AssignmentId,
                _ => false,
            };
            if (selected)
                matches.Add(record.Event);
        }
        await directory.ApplyAsync(Assert.Single(matches));
        await batch.CommitAsync(source);
    }

    static async Task<ProjectionCheckpoint> ReadBoundaryCheckpointAsync(
        IDomainEventReader events, Uuid tenantId)
    {
        var cursor = EventCursor.Start;
        await foreach (var record in events.ReadAsync(EventStreamPattern.ForPattern(
                           tenantId.ToString(), "boundaries"), cursor, CancellationToken.None))
            cursor = record.NextCursor;
        return new ProjectionCheckpoint(cursor);
    }

    static BoundaryContent Content(string statement = "SOC 2 system boundary") =>
        new(statement, "readiness", ["security"], []);

    static DateTimeOffset At(DateOnly date) =>
        new(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
}
