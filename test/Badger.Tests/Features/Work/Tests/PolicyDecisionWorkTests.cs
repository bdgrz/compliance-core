using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Services;
using Badger.Features.Policies.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Work.Services;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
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
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.ControlMappings.Readers;
using Badger.Features.Controls.Readers;
using Badger.Features.Evaluations.Readers;
using Badger.Features.Evidence.Readers;
using Badger.Features.Operations.Readers;
using Badger.Features.Policies.Aggregates;
using Badger.Features.Policies.Models;
using Badger.Features.Policies.Readers;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Risks.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Queries;
using Badger.Features.Work.Readers;
using Badger.Features.Operations.Models;
namespace Badger.Tests.Features.Work.Tests;

public sealed class PolicyDecisionWorkTests
{
    [Fact]
    public async Task ShouldShowPendingDraftReviewToIndependentProgramManagerGivenPolicyDraft()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var policyId = Policy.IdFor(fixture.TenantId, fixture.ProgramId, "POL-WORK");
        await SeedDraftAsync(fixture, policyId, fixture.LeadMemberId);

        // Act
        var managerQueue = await WorkAsync(fixture, fixture.ApproverUserId);
        var repeatedQueue = await WorkAsync(fixture, fixture.ApproverUserId);
        var authorQueue = await WorkAsync(fixture, fixture.LeadUserId);
        var outsiderQueue = await WorkAsync(fixture, fixture.OutsiderUserId);

        // Assert
        var item = Assert.Single(managerQueue.Items);
        Assert.Equal("policy_draft_review", item.Kind);
        Assert.Equal(policyId, item.SourceId);
        Assert.Contains("revision 1", item.Reason, StringComparison.Ordinal);
        Assert.Equal("review", item.NextAction);
        Assert.Equal($"/api/v1/tenants/{fixture.TenantId}/programs/{fixture.ProgramId}/" +
                     $"policies/{policyId}/reviews", item.ActionPath);
        Assert.Equal(item.WorkItemId, Assert.Single(repeatedQueue.Items).WorkItemId);
        Assert.Empty(authorQueue.Items);
        Assert.Empty(outsiderQueue.Items);
    }

    [Fact]
    public async Task ShouldRouteAcceptedDraftToIndependentApprovalGivenAcceptedReview()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        fixture.Permissions.Managers.Add(fixture.ReviewerMemberId);
        var policyId = Policy.IdFor(fixture.TenantId, fixture.ProgramId, "POL-WORK");
        await SeedDraftAsync(fixture, policyId, fixture.LeadMemberId);
        var reviewWork = Assert.Single((await WorkAsync(fixture, fixture.ApproverUserId)).Items);
        var reviewId = Uuid.CreateVersion4();
        await ApplyPolicyAsync(fixture, policyId, policy =>
        {
            Assert.Null(policy.Review(fixture.ProgramId, policy.Revision, reviewId, "accept",
                "The draft is ready.", Actor(fixture.ReviewerMemberId), fixture.ReviewerMemberId,
                At(fixture.Today).AddMinutes(1)));
            return Result.Success;
        });
        await RefreshProjectionAsync(fixture, policyId);

        // Act
        var approvalQueue = await WorkAsync(fixture, fixture.ApproverUserId);
        var authorQueue = await WorkAsync(fixture, fixture.LeadUserId);
        var reviewerQueue = await WorkAsync(fixture, fixture.ReviewerUserId);

        // Assert
        var item = Assert.Single(approvalQueue.Items);
        Assert.Equal("policy_draft_approval", item.Kind);
        Assert.Equal("approve", item.NextAction);
        Assert.Equal($"/api/v1/tenants/{fixture.TenantId}/programs/{fixture.ProgramId}/" +
                     $"policies/{policyId}/approvals", item.ActionPath);
        Assert.NotEqual(reviewWork.WorkItemId, item.WorkItemId);
        Assert.Empty(authorQueue.Items);
        Assert.Empty(reviewerQueue.Items);

        // Complete the source workflow and verify the decision work disappears.
        await ApplyPolicyAsync(fixture, policyId, policy =>
        {
            Assert.Null(policy.Approve(fixture.ProgramId, policy.Revision, Uuid.CreateVersion4(),
                reviewId, fixture.Today, true, "Approved.", null,
                Actor(fixture.ApproverMemberId), fixture.ApproverMemberId,
                At(fixture.Today).AddMinutes(2)));
            return Result.Success;
        });
        await RefreshProjectionAsync(fixture, policyId);
        Assert.Empty((await WorkAsync(fixture, fixture.ApproverUserId)).Items);
    }

    [Fact]
    public async Task ShouldTransitionRetirementReviewToIndependentApprovalGivenAcceptedReview()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        fixture.Permissions.Managers.Add(fixture.ReviewerMemberId);
        var policyId = Policy.IdFor(fixture.TenantId, fixture.ProgramId, "POL-WORK");
        await SeedApprovedPolicyAsync(fixture, policyId, fixture.Today.AddDays(-40), 12);
        await ApplyPolicyAsync(fixture, policyId, policy =>
        {
            Assert.Null(policy.ProposeRetirement(fixture.ProgramId, policy.CurrentVersion!.Version,
                fixture.Today.AddDays(30), "The policy is replaced.", Actor(fixture.LeadMemberId),
                fixture.LeadMemberId, At(fixture.Today)));
            return Result.Success;
        });
        await RefreshProjectionAsync(fixture, policyId);
        var reviewWork = Assert.Single((await WorkAsync(fixture, fixture.ApproverUserId)).Items,
            item => item.Kind == "policy_retirement_review");
        await ApplyPolicyAsync(fixture, policyId, policy =>
        {
            Assert.Null(policy.Review(fixture.ProgramId, policy.Revision, Uuid.CreateVersion4(),
                "accept", "Retirement is appropriate.", Actor(fixture.ReviewerMemberId),
                fixture.ReviewerMemberId, At(fixture.Today).AddMinutes(1)));
            return Result.Success;
        });
        await RefreshProjectionAsync(fixture, policyId);

        // Act
        var approvalQueue = await WorkAsync(fixture, fixture.ApproverUserId);
        var proposerQueue = await WorkAsync(fixture, fixture.LeadUserId);
        var reviewerQueue = await WorkAsync(fixture, fixture.ReviewerUserId);

        // Assert
        var item = Assert.Single(approvalQueue.Items,
            candidate => candidate.Kind == "policy_retirement_approval");
        Assert.Equal("approve", item.NextAction);
        Assert.Equal($"/api/v1/tenants/{fixture.TenantId}/programs/{fixture.ProgramId}/" +
                     $"policies/{policyId}/retirements", item.ActionPath);
        Assert.NotEqual(reviewWork.WorkItemId, item.WorkItemId);
        Assert.Empty(proposerQueue.Items);
        Assert.Empty(reviewerQueue.Items);
    }

    [Fact]
    public async Task ShouldQueueDuePeriodicReviewAndRemoveItAfterConfirmationGivenApprovedPolicy()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var policyId = Policy.IdFor(fixture.TenantId, fixture.ProgramId, "POL-WORK");
        var approvedOn = fixture.Today.AddMonths(-1);
        await SeedApprovedPolicyAsync(fixture, policyId, approvedOn, 1);

        // Act
        var dueQueue = await WorkAsync(fixture, fixture.ApproverUserId, horizonDays: 0);
        var item = Assert.Single(dueQueue.Items);
        await ApplyPolicyAsync(fixture, policyId, policy =>
        {
            Assert.Null(policy.ConfirmPeriodicReview(fixture.ProgramId,
                policy.CurrentVersion!.Version, Uuid.CreateVersion4(), "Reviewed this period.",
                Actor(fixture.ApproverMemberId), fixture.ApproverMemberId,
                At(fixture.Today)));
            return Result.Success;
        });
        await RefreshProjectionAsync(fixture, policyId);

        // Assert
        Assert.Equal("policy_periodic_review", item.Kind);
        Assert.Equal(approvedOn.AddMonths(1), item.DueOn);
        Assert.Equal("confirm_review", item.NextAction);
        Assert.Equal($"/api/v1/tenants/{fixture.TenantId}/programs/{fixture.ProgramId}/" +
                     $"policies/{policyId}/periodic-reviews", item.ActionPath);
        Assert.Empty((await WorkAsync(fixture, fixture.ApproverUserId, horizonDays: 0)).Items);
    }

    [Fact]
    public async Task ShouldCreateNewPeriodicReviewIdentityGivenNextReviewCycle()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var policyId = Policy.IdFor(fixture.TenantId, fixture.ProgramId, "POL-WORK");
        await SeedApprovedPolicyAsync(fixture, policyId, fixture.Today.AddMonths(-1), 1);
        var first = Assert.Single((await WorkAsync(fixture, fixture.ApproverUserId, 365)).Items);
        await ApplyPolicyAsync(fixture, policyId, policy =>
        {
            Assert.Null(policy.ConfirmPeriodicReview(fixture.ProgramId,
                policy.CurrentVersion!.Version, Uuid.CreateVersion4(), "Reviewed this period.",
                Actor(fixture.ApproverMemberId), fixture.ApproverMemberId,
                At(fixture.Today)));
            return Result.Success;
        });
        await RefreshProjectionAsync(fixture, policyId);

        // Act
        var next = Assert.Single((await WorkAsync(fixture, fixture.ApproverUserId, 365)).Items);

        // Assert
        Assert.Equal(fixture.Today.AddMonths(1), next.DueOn);
        Assert.NotEqual(first.WorkItemId, next.WorkItemId);
    }

    [Fact]
    public async Task ShouldKeepPolicyDecisionWorkWithinRequestedTenantAndProgramGivenDraft()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var policyId = Policy.IdFor(fixture.TenantId, fixture.ProgramId, "POL-WORK");
        await SeedDraftAsync(fixture, policyId, fixture.LeadMemberId);

        // Act
        var ownQueue = await WorkAsync(fixture, fixture.ApproverUserId);
        var otherProgramQueue = await fixture.AsAsync(fixture.ApproverUserId,
            new ListWork(fixture.TenantId, Uuid.CreateVersion4(), "unassigned"));
        var otherTenantQueue = await fixture.AsAsync(fixture.ApproverUserId,
            new ListWork(Uuid.CreateVersion4(), fixture.ProgramId, "unassigned"));

        // Assert
        Assert.Single(ownQueue.Items, item => item.Kind == "policy_draft_review");
        Assert.Empty(otherProgramQueue.Items);
        Assert.Empty(otherTenantQueue.Items);
    }

    [Fact]
    public async Task ShouldCreateNewWorkIdentityGivenDraftRevisionChanges()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var policyId = Policy.IdFor(fixture.TenantId, fixture.ProgramId, "POL-WORK");
        await SeedDraftAsync(fixture, policyId, fixture.LeadMemberId);
        var first = Assert.Single((await WorkAsync(fixture, fixture.ApproverUserId)).Items);

        // Act
        await ApplyPolicyAsync(fixture, policyId, policy =>
        {
            Assert.Null(policy.Revise(fixture.ProgramId, policy.Revision,
                Content("Revised Access Control Policy"), Actor(fixture.LeadMemberId),
                fixture.LeadMemberId, At(fixture.Today).AddMinutes(1)));
            return Result.Success;
        });
        await RefreshProjectionAsync(fixture, policyId);
        var revised = Assert.Single((await WorkAsync(fixture, fixture.ApproverUserId)).Items);

        // Assert
        Assert.Equal("policy_draft_review", revised.Kind);
        Assert.Contains("revision 2", revised.Reason, StringComparison.Ordinal);
        Assert.NotEqual(first.WorkItemId, revised.WorkItemId);
    }

    [Fact]
    public async Task ShouldReturnTransientConflictGivenPolicyProjectionAheadOfSource()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var policyId = Policy.IdFor(fixture.TenantId, fixture.ProgramId, "POL-WORK");
        await SeedDraftAsync(fixture, policyId, fixture.LeadMemberId);
        var projected = fixture.Policies.Find(policyId)!;
        fixture.Policies.Add(projected with { PendingStatus = null });

        // Act
        var stale = await fixture.Scenario(fixture.ApproverUserId)
            .When(new ListWork(fixture.TenantId, fixture.ProgramId, "unassigned"), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);

        // Assert
        Assert.True(stale.Error!.IsTransient);
    }

    [Fact]
    public async Task ShouldOmitPeriodicReviewBeyondQueueHorizonGivenFutureDueDate()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await SeedApprovedPolicyAsync(fixture, Policy.IdFor(fixture.TenantId, fixture.ProgramId, "POL-WORK"), fixture.Today, 2);

        // Act
        var queue = await WorkAsync(fixture, fixture.ApproverUserId);

        // Assert
        Assert.Empty(queue.Items);
    }

    [Fact]
    public async Task ShouldIncludePeriodicReviewGivenDueDateMatchesQueueHorizon()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await SeedApprovedPolicyAsync(fixture, Policy.IdFor(fixture.TenantId, fixture.ProgramId,
            "POL-WORK"), fixture.Today, 1);
        var dueOn = fixture.Today.AddMonths(1);
        var horizonDays = dueOn.DayNumber - fixture.Today.DayNumber;

        // Act
        var beforeDue = await WorkAsync(fixture, fixture.ApproverUserId, horizonDays - 1);
        var atDue = await WorkAsync(fixture, fixture.ApproverUserId, horizonDays);

        // Assert
        Assert.Empty(beforeDue.Items);
        Assert.Equal(dueOn, Assert.Single(atDue.Items).DueOn);
    }

    [Fact]
    public async Task ShouldListProjectedPolicyDecisionWithoutLiveDuplicateGivenCaughtUpProjection()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var policyId = Policy.IdFor(fixture.TenantId, fixture.ProgramId, "POL-WORK");
        await SeedDraftAsync(fixture, policyId, fixture.LeadMemberId);
        var sourceItem = Assert.Single((await WorkAsync(fixture, fixture.ApproverUserId)).Items);
        var candidate = new WorkCandidate(sourceItem.WorkItemId, sourceItem.Kind,
            sourceItem.SourceId, sourceItem.ControlId, sourceItem.FindingId, sourceItem.Summary,
            sourceItem.Reason, sourceItem.DueOn, sourceItem.Materiality, sourceItem.NextAction,
            sourceItem.ActionPath, sourceItem.Responsible, null,
            new HashSet<Uuid> { fixture.LeadMemberId }, sourceItem.CreatedAt);
        var events = fixture.Provider.GetRequiredService<IDomainEventReader>();
        var checkpoint = await ReadPolicyCheckpointAsync(events, fixture.TenantId);
        var projected = new PolicyDecisionWorkProjectionReader(checkpoint, [candidate]);
        var consistency = new WorkQueueReadConsistency(events, [projected]);
        await using var scope = fixture.Provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var queue = new WorkQueueReader(services.GetRequiredService<IAggregateReader>(), services.GetRequiredService<WorkAssignmentReader>(), services.GetRequiredService<ControlReader>(), services.GetRequiredService<PolicyReader>(),
            services.GetRequiredService<OperatingAuthority>(), TimeProvider.System, consistency,
            policies: fixture.Policies, accountableWorkItems: [projected],
            operatingReader: services.GetRequiredService<ControlOperationsReader>(),
            mappingReader: services.GetRequiredService<ControlMappingReader>(),
            applicabilityReader: services.GetRequiredService<ApplicabilityReader>(),
            evaluationReader: services.GetRequiredService<ControlEvaluationReader>(),
            riskGovernance: services.GetRequiredService<Badger.Features.Risks.Readers.RiskGovernanceReader>(),
            evidenceRequests: services.GetRequiredService<Badger.Features.Evidence.Readers.EvidenceRequestReader>());
        var actor = new OperationsActor(fixture.ApproverUserId, fixture.ApproverMemberId,
            "Approver");

        // Act
        var read = await queue.ReadAsync(fixture.TenantId, fixture.ProgramId, actor, 30,
            CancellationToken.None);

        // Assert
        Assert.True(read.IsSuccess);
        Assert.Single(read.Value.Entries, entry => entry.Candidate.Kind == "policy_draft_review");
    }

    static Task<WorkQueueView> WorkAsync(OperationsFixture fixture, Uuid userId,
        int? horizonDays = null) =>
        fixture.AsAsync(userId, new ListWork(fixture.TenantId, fixture.ProgramId, "unassigned",
            horizonDays));

    static async Task<ProjectionCheckpoint> ReadPolicyCheckpointAsync(IDomainEventReader events,
        Uuid tenantId)
    {
        var cursor = EventCursor.Start;
        await foreach (var record in events.ReadAsync(EventStreamPattern.ForPattern(
                           tenantId.ToString(), "policies"), cursor, CancellationToken.None))
            cursor = record.NextCursor;
        return new ProjectionCheckpoint(cursor);
    }

    static Task SeedDraftAsync(OperationsFixture fixture, Uuid policyId, Uuid authorMemberId) =>
        SeedDraftAsync(fixture, policyId, authorMemberId, 12);

    static async Task SeedDraftAsync(OperationsFixture fixture, Uuid policyId, Uuid authorMemberId,
        int cadenceMonths)
    {
        await ApplyPolicyAsync(fixture, policyId, policy =>
        {
            Assert.True(policy.Create(fixture.ProgramId, Uuid.CreateVersion4(), "POL-WORK",
                Content(cadenceMonths: cadenceMonths), Actor(authorMemberId), authorMemberId,
                At(fixture.Today)).IsSuccess);
            return Result.Success;
        });
        await RefreshProjectionAsync(fixture, policyId);
    }

    static async Task SeedApprovedPolicyAsync(OperationsFixture fixture, Uuid policyId,
        DateOnly approvedOn, int cadenceMonths)
    {
        await SeedDraftAsync(fixture, policyId, fixture.LeadMemberId, cadenceMonths);
        var reviewId = Uuid.CreateVersion4();
        await ApplyPolicyAsync(fixture, policyId, policy =>
        {
            Assert.Null(policy.Review(fixture.ProgramId, policy.Revision, reviewId, "accept",
                "The draft is ready.", Actor(fixture.ReviewerMemberId), fixture.ReviewerMemberId,
                At(approvedOn).AddMinutes(1)));
            Assert.Null(policy.Approve(fixture.ProgramId, policy.Revision, Uuid.CreateVersion4(),
                reviewId, approvedOn, true, "Approve the policy.", null,
                Actor(fixture.ApproverMemberId), fixture.ApproverMemberId,
                At(approvedOn).AddMinutes(2)));
            return Result.Success;
        });
        await RefreshProjectionAsync(fixture, policyId);
    }

    static async Task ApplyPolicyAsync(OperationsFixture fixture, Uuid policyId,
        Func<PolicyRules, Result> apply) =>
        await ProgramManagementServices.SeedAsync(fixture.Provider,
            new PolicyRules(fixture.TenantId, policyId), apply);

    static async Task RefreshProjectionAsync(OperationsFixture fixture, Uuid policyId)
    {
        var policy = await ProgramManagementServices.HydrateAsync(fixture.Provider,
            new PolicyRules(fixture.TenantId, policyId));
        fixture.Policies.Add(policy.ToView(fixture.Today) is { } view
            ? new PolicySummaryView(view.TenantId, view.ProgramId, view.PolicyId, view.Identifier,
                view.Draft?.Title ?? policy.CurrentVersion?.Content.Title ?? view.Identifier,
                view.Status, view.PendingStatus, view.Revision, view.CurrentVersion,
                view.CurrentEffectiveFrom, view.NextReviewDueOn, view.ReviewOverdue,
                view.LastChangedAt)
            : throw new InvalidOperationException("The test policy is not visible."));
    }

    static PolicyContent Content(string title = "Access Control Policy", int cadenceMonths = 12) =>
        new(title, "Govern access", PolicyAudience.CoreSecurity, null, cadenceMonths, "Body", null,
            "Security owner", []);

    static ActorReference Actor(Uuid memberId) => ActorReference.ForMember(memberId,
        memberId.ToString());

    static DateTimeOffset At(DateOnly date) =>
        new(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

    sealed class PolicyDecisionWorkProjectionReader(ProjectionCheckpoint checkpoint,
        IReadOnlyList<WorkCandidate> candidates) : IAccountableWorkItemDirectoryReader
    {
        public string ProjectorName => "TestPolicyDecisionWorkItems";

        public IReadOnlyCollection<string> ProjectedKinds =>
        [
            "policy_draft_review", "policy_draft_approval", "policy_retirement_review",
            "policy_retirement_approval", "policy_periodic_review",
        ];

        public EventStreamPattern SourcePattern(Uuid tenantId) =>
            EventStreamPattern.ForPattern(tenantId.ToString(), "policies");

        public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
            CancellationToken ct = default) => ValueTask.FromResult(checkpoint);

        public ValueTask<Result<IReadOnlyList<WorkCandidate>>> LoadProgramAsync(Uuid tenantId,
            Uuid programId, CancellationToken ct = default) =>
            ValueTask.FromResult(Result<IReadOnlyList<WorkCandidate>>.Success(candidates));

        public ValueTask<Result<IReadOnlyList<WorkCandidate>>> LoadProgramAsync(Uuid tenantId,
            Uuid programId, DateOnly today, DateOnly horizon, Uuid? workItemId,
            CancellationToken ct = default) =>
            ValueTask.FromResult(Result<IReadOnlyList<WorkCandidate>>.Success(candidates
                .Where(candidate => candidate.DueOn is null || candidate.DueOn <= horizon)
                .Where(candidate => workItemId is not { } wanted ||
                                    candidate.WorkItemId == wanted).ToArray()));
    }
}
