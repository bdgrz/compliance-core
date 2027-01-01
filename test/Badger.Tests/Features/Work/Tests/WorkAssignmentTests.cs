using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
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
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Work.Readers;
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
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Operations.Commands;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Aggregates;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Events;
using Badger.Features.Work.Queries;
using Badger.Features.Content.Persistence;
namespace Badger.Tests.Features.Work.Tests;

public sealed class WorkAssignmentTests
{
    [Fact]
    public void ShouldIsolateAssignmentStreamsGivenIndependentProgramsAndItems()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var workItemId = Uuid.CreateVersion4();

        // Act
        var assignment = new WorkItemAssignment(tenantId, programId, workItemId);
        var otherWorkItem = new WorkItemAssignment(tenantId, programId, Uuid.CreateVersion4());
        var otherProgram = new WorkItemAssignment(tenantId, Uuid.CreateVersion4(), workItemId);

        // Assert
        Assert.NotEqual(assignment.Stream, otherWorkItem.Stream);
        Assert.NotEqual(assignment.Stream, otherProgram.Stream);
        Assert.NotEqual(assignment.Id, otherProgram.Id);
    }

    [Fact]
    public async Task ShouldClaimTeamWorkGivenEligibleTeamMember()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.AddToTeamAsync(fixture.BackupUserId);
        await fixture.AddToTeamAsync(fixture.OwnerUserId);
        await fixture.PlanAsync(owner: new OperatingHolder("team", fixture.TeamId));
        var unassigned = await fixture.AsAsync(fixture.BackupUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId, "unassigned"));
        var item = unassigned.Items[0];
        Assert.Null(item.AssigneeMemberId);
        await fixture.Scenario(fixture.OutsiderUserId)
            .When(new ClaimWorkItem(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, item.WorkItemId, 0), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.NotFound);

        // Act
        var claimed = await fixture.AsAsync(fixture.BackupUserId,
            new ClaimWorkItem(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, item.WorkItemId, 0));

        // Assert
        Assert.Equal(fixture.BackupMemberId, claimed.Item.AssigneeMemberId);
        var entry = Assert.Single(claimed.History);
        Assert.Equal("claim", entry.Action);
        Assert.Equal(fixture.BackupMemberId.ToString(), entry.By.Id);
        await fixture.Scenario(fixture.OwnerUserId)
            .When(new ClaimWorkItem(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, item.WorkItemId, 1), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);
        var mine = await fixture.AsAsync(fixture.BackupUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId));
        Assert.Contains(mine.Items, work => work.WorkItemId == item.WorkItemId);
        var team = await fixture.AsAsync(fixture.OwnerUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId, "team"));
        Assert.Contains(team.Items, work => work.WorkItemId == item.WorkItemId);
    }

    [Fact]
    public async Task ShouldRejectReviewAssignmentGivenPerformerSeparationOfDuties()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync();
        var missed = (await fixture.OccurrencesAsync("missed"))[0];
        await fixture.AsAsync(fixture.OwnerUserId, fixture.Attest(missed));
        var review = Assert.Single((await fixture.AsAsync(fixture.ReviewerUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId))).Items);

        // Act
        var performer = fixture.Scenario(fixture.LeadUserId).When(new AssignWorkItem(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, review.WorkItemId, 0, fixture.OwnerMemberId), TestContext.Current.CancellationToken);

        // Assert
        await performer.ExpectFailure(RequestErrorKind.Validation);
        await fixture.Scenario(fixture.ReviewerUserId).When(new AssignWorkItem(Uuid.CreateVersion4(), fixture.TenantId,
                fixture.ProgramId, review.WorkItemId, 0, fixture.ReviewerMemberId), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Forbidden);
    }

    [Fact]
    public async Task ShouldAssignRiskCompletionReviewToEligibleReviewerGivenSubmittedCompletion()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var riskId = Uuid.CreateVersion4();
        var actionId = Uuid.CreateVersion4();
        var evidenceId = Uuid.CreateVersion4();
        var submissionId = Uuid.CreateVersion4();
        var lead = ActorReference.ForMember(fixture.LeadMemberId, "Lead");
        var now = DateTimeOffset.UtcNow;
        await EvidenceSeeds.OpenAsync(fixture.Provider, fixture.TenantId, fixture.ProgramId, evidenceId, "MFA export", "Upload the policy.", fixture.OwnerMemberId, fixture.Today.AddDays(5), null, lead, now);
        await EvidenceSeeds.FulfilAsync(fixture.Provider, fixture.TenantId, fixture.ProgramId, evidenceId, Uuid.CreateVersion4(), lead, now);
        await RiskSeeds.AddActionAsync(fixture.Provider, fixture.TenantId, fixture.ProgramId, riskId, actionId, "Enforce MFA", "MFA is required for every administrator.", "Identity provider policy export.", fixture.Today.AddDays(9), fixture.OwnerMemberId, [evidenceId], lead, now);
        await RiskSeeds.SubmitActionAsync(fixture.Provider, fixture.TenantId, fixture.ProgramId, riskId, actionId, submissionId, "MFA enforced on all administrators.", [evidenceId], fixture.LeadMemberId, lead, now);
        var managerQueue = await fixture.AsAsync(fixture.LeadUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId, "all"));
        var review = Assert.Single(managerQueue.Items,
            item => item.Kind == "risk_treatment_action_review");

        // Act
        await fixture.Scenario(fixture.LeadUserId).When(new AssignWorkItem(Uuid.CreateVersion4(), fixture.TenantId,
                fixture.ProgramId, review.WorkItemId, 0, fixture.OwnerMemberId,
                "Action owner cannot review own work."), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Validation);
        await fixture.Scenario(fixture.LeadUserId).When(new AssignWorkItem(Uuid.CreateVersion4(), fixture.TenantId,
                fixture.ProgramId, review.WorkItemId, 0, fixture.ReviewerMemberId,
                "Reviewer has no scoped program-management grant."), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Validation);
        var assigned = await fixture.AsAsync(fixture.LeadUserId, new AssignWorkItem(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, review.WorkItemId, 0,
            fixture.ApproverMemberId, "Independent completion review."));
        var reviewerQueue = await fixture.AsAsync(fixture.ApproverUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId));
        await RiskSeeds.ReviewActionAsync(fixture.Provider, fixture.TenantId, fixture.ProgramId, riskId, actionId, "accept", "Evidence proves the target state.", ActorReference.ForMember(fixture.ApproverMemberId, "Approver"), DateTimeOffset.UtcNow);
        var afterReview = await fixture.AsAsync(fixture.ApproverUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId));

        // Assert
        Assert.Equal(submissionId, review.SourceId);
        Assert.Equal("review", review.NextAction);
        Assert.EndsWith($"/risks/{riskId}/treatment-actions/{actionId}/completion-reviews",
            review.ActionPath, StringComparison.Ordinal);
        Assert.Null(review.AssigneeMemberId);
        Assert.Equal(fixture.ApproverMemberId, assigned.Item.AssigneeMemberId);
        Assert.Contains(reviewerQueue.Items,
            item => item.WorkItemId == review.WorkItemId &&
                    item.AssigneeMemberId == fixture.ApproverMemberId);
        Assert.DoesNotContain(afterReview.Items, item => item.WorkItemId == review.WorkItemId);
    }

    [Fact]
    public async Task ShouldReassignWithHistoryGivenProgramManager()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync(backup: new OperatingHolder("member", fixture.BackupMemberId));
        var item = (await fixture.AsAsync(fixture.OwnerUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId))).Items[0];

        // Act
        var reassigned = await fixture.AsAsync(fixture.LeadUserId, new AssignWorkItem(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, item.WorkItemId, 0, fixture.BackupMemberId,
            "Owner is on leave."));

        // Assert
        Assert.Equal(fixture.BackupMemberId, reassigned.Item.AssigneeMemberId);
        var entry = Assert.Single(reassigned.History);
        Assert.Equal("reassign", entry.Action);
        Assert.Equal(fixture.OwnerMemberId, entry.PreviousAssigneeMemberId);
        Assert.Equal(fixture.LeadMemberId.ToString(), entry.By.Id);
        await fixture.Scenario(fixture.LeadUserId).When(new AssignWorkItem(Uuid.CreateVersion4(), fixture.TenantId,
                fixture.ProgramId, item.WorkItemId, 1, fixture.Member(fixture.OutsiderUserId)), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Validation);
        await fixture.Scenario(fixture.LeadUserId).When(new AssignWorkItem(Uuid.CreateVersion4(), fixture.TenantId,
                fixture.ProgramId, item.WorkItemId, 0, fixture.OwnerMemberId), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);
    }

    [Fact]
    public async Task ShouldPersistAssignmentInItsOwnWorkItemStreamGivenAssignment()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync(backup: new OperatingHolder("member", fixture.BackupMemberId));
        var item = (await fixture.AsAsync(fixture.OwnerUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId))).Items[0];

        // Act
        await fixture.AsAsync(fixture.LeadUserId, new AssignWorkItem(Uuid.CreateVersion4(), fixture.TenantId,
            fixture.ProgramId, item.WorkItemId, 0, fixture.BackupMemberId));

        // Assert
        var stream = new EventStreamAddress(fixture.TenantId.ToString(),
            WorkItemAssignment.Area,
            WorkItemAssignment.IdFor(fixture.ProgramId, item.WorkItemId).ToString());
        var persisted = new List<DomainEvent>();
        await foreach (var record in fixture.Provider.GetRequiredService<IEventStore>()
                           .ReadAsync(stream, 0, CancellationToken.None))
            persisted.Add(record.Event);
        Assert.IsType<WorkItemAssignmentRecorded>(Assert.Single(persisted));
    }

    [Fact]
    public async Task ShouldCarryLegacyAssignmentIntoWorkItemStreamGivenFirstChange()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync(backup: new OperatingHolder("member", fixture.BackupMemberId));
        var item = (await fixture.AsAsync(fixture.OwnerUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId))).Items[0];
        var legacyReason = "Recorded before per-item streams.";
        var legacyAt = DateTimeOffset.UtcNow.AddMinutes(-1);
        var legacyEvent = new WorkItemAssigned(fixture.TenantId, fixture.ProgramId,
            item.WorkItemId, 1, "assign", fixture.OwnerMemberId, null, legacyReason,
            ActorReference.ForMember(fixture.LeadMemberId, "Lead"), legacyAt);
        await fixture.Provider.GetRequiredService<IEventStore>().AppendAsync(new EventStreamAddress(fixture.TenantId.ToString(), "work-assignments",
                fixture.ProgramId.ToString()), 0, [DomainEventSeed.Attach(legacyEvent, fixture.ProgramId, 1)], TestContext.Current.CancellationToken);
        var before = await fixture.AsAsync(fixture.OwnerUserId,
            new GetWorkItem(fixture.TenantId, fixture.ProgramId, item.WorkItemId));

        // Act
        var delegated = await fixture.AsAsync(fixture.OwnerUserId, new DelegateWorkItem(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, item.WorkItemId, 1,
            fixture.BackupMemberId, "Preserve the existing assignment history."));
        var reloaded = await fixture.AsAsync(fixture.BackupUserId,
            new GetWorkItem(fixture.TenantId, fixture.ProgramId, item.WorkItemId));

        // Assert
        Assert.Equal(fixture.OwnerMemberId, before.Item.AssigneeMemberId);
        Assert.Equal(legacyReason, Assert.Single(before.History).Reason);
        Assert.Equal(fixture.BackupMemberId, delegated.Item.AssigneeMemberId);
        Assert.Equal(2, delegated.Item.AssignmentRevision);
        Assert.Equal(legacyReason, delegated.History[0].Reason);
        Assert.Equal("delegate", delegated.History[1].Action);
        Assert.Equal(fixture.BackupMemberId, reloaded.Item.AssigneeMemberId);
        Assert.Equal(legacyReason, reloaded.History[0].Reason);
        Assert.Equal("delegate", reloaded.History[1].Action);
        var stream = new EventStreamAddress(fixture.TenantId.ToString(),
            WorkItemAssignment.Area,
            WorkItemAssignment.IdFor(fixture.ProgramId, item.WorkItemId).ToString());
        var persisted = new List<DomainEvent>();
        await foreach (var record in fixture.Provider.GetRequiredService<IEventStore>()
                           .ReadAsync(stream, 0, CancellationToken.None))
            persisted.Add(record.Event);
        Assert.Equal(2, persisted.Count);
        Assert.IsType<WorkAssignmentLegacyHistoryImported>(persisted[0]);
        var fact = Assert.IsType<WorkItemAssignmentRecorded>(persisted[1]);
        var change = await fixture.Content.ReadJsonAsync<WorkAssignmentChangeContent>(fixture.TenantId.ToString(), fact.Change, ct: TestContext.Current.CancellationToken);
        Assert.Equal("delegate", change.Entry.Action);
    }

    [Fact]
    public async Task ShouldDelegateGivenCurrentAssigneeAndEligibleTarget()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync(backup: new OperatingHolder("member", fixture.BackupMemberId));
        var item = (await fixture.AsAsync(fixture.OwnerUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId))).Items[0];
        await fixture.Scenario(fixture.OwnerUserId).When(new DelegateWorkItem(Uuid.CreateVersion4(), fixture.TenantId,
                fixture.ProgramId, item.WorkItemId, 0, fixture.Member(fixture.OutsiderUserId),
                "Busy."), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Validation);
        await fixture.Scenario(fixture.BackupUserId).When(new DelegateWorkItem(Uuid.CreateVersion4(), fixture.TenantId,
                fixture.ProgramId, item.WorkItemId, 0, fixture.BackupMemberId, "Mine now."), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Forbidden);

        // Act
        var delegated = await fixture.AsAsync(fixture.OwnerUserId, new DelegateWorkItem(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, item.WorkItemId, 0, fixture.BackupMemberId,
            "Travelling this week."));

        // Assert
        Assert.Equal(fixture.BackupMemberId, delegated.Item.AssigneeMemberId);
        Assert.Equal("delegate", Assert.Single(delegated.History).Action);
        var backup = await fixture.AsAsync(fixture.BackupUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId));
        Assert.Contains(backup.Items, work => work.WorkItemId == item.WorkItemId);
    }

    [Fact]
    public async Task ShouldEscalateOnceWithoutReassignmentGivenAssignee()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await WorkTestData.AddActionsAsync(fixture, fixture.OwnerMemberId, fixture.Today.AddDays(3));
        var item = Assert.Single((await fixture.AsAsync(fixture.OwnerUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId))).Items);

        // Act
        var escalated = await fixture.AsAsync(fixture.OwnerUserId, new EscalateWorkItem(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, item.WorkItemId, 0, "Blocked by vendor."));

        // Assert
        Assert.True(escalated.Item.Escalated);
        Assert.Equal("member", escalated.Item.EscalatedBy);
        Assert.Equal(fixture.OwnerMemberId, escalated.Item.AssigneeMemberId);
        await fixture.Scenario(fixture.OwnerUserId).When(new EscalateWorkItem(Uuid.CreateVersion4(), fixture.TenantId,
                fixture.ProgramId, item.WorkItemId, 1, "Again."), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);
        var lead = await fixture.AsAsync(fixture.LeadUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId, "escalated"));
        Assert.Equal(item.WorkItemId, Assert.Single(lead.Items).WorkItemId);
        Assert.Equal(1, lead.Counts.Escalated);
    }

    [Fact]
    public async Task ShouldEscalateBySystemGivenSevenDaysOverdue()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await WorkTestData.AddActionsAsync(fixture, fixture.OwnerMemberId,
            fixture.Today.AddDays(-7), fixture.Today.AddDays(-6));

        await using var scope = fixture.Provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var sweep = new Badger.Features.Work.Services.WorkEscalationSweep(
            services.GetRequiredService<Badger.Features.Tenants.Readers.ITenantDirectoryReader>(),
            services.GetRequiredService<Badger.Features.Tenants.Contracts.ITenantActivity>(),
            services.GetRequiredService<IProgramDirectoryReader>(), services.GetRequiredService<WorkQueueReader>(),
            services.GetRequiredService<IAggregateExecutor>(), services.GetRequiredService<TimeProvider>());

        // Act
        await sweep.ProcessProgramAsync(fixture.TenantId, fixture.ProgramId, CancellationToken.None);
        await sweep.ProcessProgramAsync(fixture.TenantId, fixture.ProgramId, CancellationToken.None);
        var lead = await fixture.AsAsync(fixture.LeadUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId, "escalated"));

        // Assert
        var item = Assert.Single(lead.Items);
        Assert.Equal(1, item.AssignmentRevision);
        Assert.Equal("system", item.EscalatedBy);
        Assert.Equal(fixture.OwnerMemberId, item.AssigneeMemberId);
        await fixture.Scenario(fixture.OwnerUserId).When(new EscalateWorkItem(Uuid.CreateVersion4(), fixture.TenantId,
                fixture.ProgramId, item.WorkItemId, 0, "Duplicate."), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);
    }

    [Fact]
    public async Task ShouldNotDefaultReviewToRecorderGivenReviewerRecordedAttestation()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var proposed = await fixture.ProposeAsync(0,
            owner: new OperatingHolder("person", fixture.PersonId),
            reviewer: fixture.ApproverMemberId);
        await fixture.AsAsync(fixture.ApproverUserId, new ApproveControlOperatingPlan(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, fixture.ControlId, proposed.Revision,
            proposed.PlanVersionId, "Independent approval."));
        var missed = (await fixture.OccurrencesAsync("missed"))[0];
        await fixture.AsAsync(fixture.ApproverUserId,
            fixture.Attest(missed, personId: fixture.PersonId));

        // Act
        var all = await fixture.AsAsync(fixture.ApproverUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId, "all"));

        // Assert
        var review = Assert.Single(all.Items, item => item.Kind == "occurrence_review");
        Assert.Null(review.AssigneeMemberId);
        Assert.DoesNotContain((await fixture.AsAsync(fixture.ApproverUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId))).Items,
            item => item.WorkItemId == review.WorkItemId);
        Assert.DoesNotContain(await fixture.AsAsync(fixture.ApproverUserId,
            new ListWorkReminders(fixture.TenantId, fixture.ProgramId)),
            reminder => reminder.WorkItemId == review.WorkItemId && reminder.Kind != "escalated");
        var digest = await fixture.AsAsync(fixture.ApproverUserId,
            new GetWorkDigest(fixture.TenantId, fixture.ProgramId));
        Assert.DoesNotContain(digest.Overdue.Concat(digest.DueSoon),
            item => item.WorkItemId == review.WorkItemId);
    }

    [Fact]
    public async Task ShouldKeepEscalationGivenReassignment()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync(backup: new OperatingHolder("member", fixture.BackupMemberId));
        var item = (await fixture.AsAsync(fixture.OwnerUserId,
                new ListWork(fixture.TenantId, fixture.ProgramId))).Items
            .First(work => work.DueOn >= fixture.Today);
        await fixture.AsAsync(fixture.OwnerUserId, new EscalateWorkItem(Uuid.CreateVersion4(), fixture.TenantId,
            fixture.ProgramId, item.WorkItemId, 0, "Blocked."));

        // Act
        var reassigned = await fixture.AsAsync(fixture.LeadUserId, new AssignWorkItem(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, item.WorkItemId, 1, fixture.BackupMemberId));

        // Assert
        Assert.True(reassigned.Item.Escalated);
        Assert.Equal("member", reassigned.Item.EscalatedBy);
    }
}
