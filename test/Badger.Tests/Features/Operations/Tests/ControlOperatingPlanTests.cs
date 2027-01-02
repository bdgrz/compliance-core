using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Commands;
using Badger.Features.Operations.Queries;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Commands;
using Badger.Tests;
namespace Badger.Tests.Features.Operations.Tests;

public sealed class ControlOperatingPlanTests
{
    [Fact]
    public async Task ShouldPutPlanIntoEffectGivenIndependentApproval()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var proposed = await fixture.ProposeAsync(0,
            backup: new OperatingHolder("member", fixture.BackupMemberId));

        // Act
        var approved = await fixture.AsAsync(fixture.ApproverUserId,
            new ApproveControlOperatingPlan(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
                fixture.ControlId, proposed.Revision, proposed.PlanVersionId, "Looks right."));

        // Assert
        Assert.Equal("pending_approval", proposed.Status);
        Assert.Equal("approved", approved.Status);
        Assert.Equal(fixture.ControlVersionId, approved.ControlVersionId);
        Assert.Equal(["Signed review record", "Ticket for each removal"], approved.ExpectedEvidence);
        Assert.StartsWith("Every month starting", approved.CadenceDescription, StringComparison.Ordinal);
        Assert.Equal(fixture.ApproverMemberId.ToString(), approved.ApprovedBy!.Id);
        var plans = await fixture.GetPlansAsync();
        Assert.Equal(approved.PlanVersionId, plans.Current!.PlanVersionId);
        Assert.Null(plans.Pending);
    }

    [Fact]
    public async Task ShouldRejectApprovalGivenProposerApprovesOwnPlan()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var proposed = await fixture.ProposeAsync(0);

        // Act
        var denied = await PersonalOperatingPlanApprovalTransportTests.HttpAsync(fixture.Provider, fixture.LeadUserId,
            new ApproveControlOperatingPlan(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
                fixture.ControlId, proposed.Revision, proposed.PlanVersionId, "Mine."), RequestErrorKind.Forbidden);

        // Assert
        Assert.Equal("The member who proposed an operating plan cannot approve it.", denied.Error!.Message);
    }

    [Fact]
    public async Task ShouldRejectProposalGivenContributorWithoutProgramManagement()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();

        await fixture.Scenario(fixture.OwnerUserId)
            // Act
            .When(fixture.Propose(0), TestContext.Current.CancellationToken)
            // Assert
            .ExpectFailure(RequestErrorKind.Forbidden);
    }

    [Fact]
    public async Task ShouldRequireWaiverGivenReviewerAlsoHoldsOwnership()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var selfReview = fixture.Propose(0, reviewer: fixture.OwnerMemberId);
        await fixture.Scenario(fixture.LeadUserId).When(selfReview, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);
        var waiverId = await fixture.ApprovedWaiverAsync(new SeparationOfDutiesWaiverScope(
            SeparationOfDutiesRecordTypes.ControlOperatingPlan, fixture.ControlId,
            fixture.ControlVersionId, 1, SeparationOfDutiesActions.Review), fixture.OwnerMemberId);

        // Act
        var proposed = await fixture.AsAsync(fixture.LeadUserId,
            selfReview with { SeparationOfDutiesWaiverId = waiverId });

        // Assert
        Assert.Equal(waiverId, proposed.ProposalSeparationOfDutiesWaiverId);
    }

    [Fact]
    public async Task ShouldRejectProposalGivenStaleRevisionOrPendingPlan()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.ProposeAsync(0);

        await fixture.Scenario(fixture.LeadUserId)
            // Act
            .When(fixture.Propose(0), TestContext.Current.CancellationToken)
            // Assert
            .ExpectFailure(RequestErrorKind.Conflict);
        await fixture.Scenario(fixture.LeadUserId).When(fixture.Propose(1), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);
    }

    [Fact]
    public async Task ShouldReplacePendingPlanGivenControlVersionChangedWhilePlanWasPending()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var stuck = await fixture.ProposeAsync(0);
        await fixture.SucceedControlAsync(fixture.Today.AddDays(-10));
        await PersonalOperatingPlanApprovalTransportTests.HttpAsync(fixture.Provider, fixture.ApproverUserId,
            new ApproveControlOperatingPlan(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
                fixture.ControlId, stuck.Revision, stuck.PlanVersionId, "Too late."), RequestErrorKind.Conflict);
        var request = fixture.Propose(1, cadence: new ControlCadence("recurring", "monthly", fixture.Today, 5),
            effectiveFrom: fixture.Today);
        var unnamed = request with { ControlVersionId = fixture.SuccessorControlVersionId };
        await fixture.Scenario(fixture.LeadUserId).When(unnamed, TestContext.Current.CancellationToken)
            .ExpectFailure(RequestErrorKind.Conflict);

        // Act
        var replacement = await fixture.AsAsync(fixture.LeadUserId,
            unnamed with { ReplacesPlanVersionId = stuck.PlanVersionId });
        await fixture.AsAsync(fixture.ApproverUserId, new ApproveControlOperatingPlan(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, fixture.ControlId, replacement.Revision, replacement.PlanVersionId,
            "Independent approval."));

        // Assert
        var plans = await fixture.GetPlansAsync();
        Assert.Equal(3, plans.Revision);
        Assert.Null(plans.Pending);
        Assert.Equal(replacement.PlanVersionId, plans.Current!.PlanVersionId);
        Assert.Equal(["replaced", "approved"], plans.History.Select(static plan => plan.Status));
        Assert.Null(plans.History[0].EffectiveUntil);
    }

    [Fact]
    public async Task ShouldRejectProposalGivenInactiveHolderOrInvalidCadence()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.SuspendAsync(fixture.BackupUserId);

        await fixture.Scenario(fixture.LeadUserId)
            // Act
            .When(fixture.Propose(0, backup: new OperatingHolder("member", fixture.BackupMemberId)), TestContext.Current.CancellationToken)
            // Assert
            .ExpectFailure(RequestErrorKind.Validation);
        await fixture.Scenario(fixture.LeadUserId)
            .When(fixture.Propose(0, cadence: new ControlCadence("recurring", "hourly",
                fixture.ControlEffectiveFrom, 1)), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Validation);
        await fixture.Scenario(fixture.LeadUserId)
            .When(fixture.Propose(0, owner: new OperatingHolder("person", Uuid.CreateVersion4())), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Validation);
    }

    [Fact]
    public async Task ShouldShowBlockersGivenActiveControlWithoutPlanThenMissedOccurrences()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var before = await fixture.BlockersAsync();

        // Act
        await fixture.PlanAsync();
        var after = await fixture.BlockersAsync();

        // Assert
        Assert.Equal("missing_plan", Assert.Single(before).Kind);
        Assert.DoesNotContain(after, blocker => blocker.Kind == "missing_plan");
        Assert.Contains(after, blocker => blocker.Kind == "missed_occurrence" &&
            blocker.OccurrenceId is not null);
    }

    [Fact]
    public async Task ShouldShowOwnerInactiveBlockerGivenDeprovisionedOwner()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync();

        // Act
        await fixture.SuspendAsync(fixture.OwnerUserId);

        // Assert
        Assert.Contains(await fixture.BlockersAsync(), blocker => blocker.Kind == "owner_inactive");
    }

    [Fact]
    public async Task ShouldShowCurrentAndUpcomingWorkGivenOwnerThroughTeam()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.AddToTeamAsync(fixture.OwnerUserId);
        await fixture.PlanAsync(owner: new OperatingHolder("team", fixture.TeamId));

        // Act
        var work = await fixture.AsAsync(fixture.OwnerUserId, new ListMyControlWork(
            fixture.TenantId, fixture.ProgramId, 40));
        await fixture.RemoveFromTeamAsync(fixture.OwnerUserId);
        var afterRemoval = await fixture.AsAsync(fixture.OwnerUserId, new ListMyControlWork(
            fixture.TenantId, fixture.ProgramId, 40));
        var reviewer = await fixture.AsAsync(fixture.ReviewerUserId, new ListMyControlWork(
            fixture.TenantId, fixture.ProgramId));

        // Assert
        var responsibility = Assert.Single(work.Responsibilities);
        Assert.Equal("owner", responsibility.Role);
        Assert.Equal("team", responsibility.Holder.Kind);
        Assert.Contains(work.Items, item => item.Kind == "control_occurrence" && item.Overdue);
        Assert.Contains(work.Items, item => item.Kind == "control_occurrence" && !item.Overdue);
        Assert.Equal(work.Items.OrderBy(item => item.DueOn).Select(item => item.SourceId),
            work.Items.Select(item => item.SourceId));
        Assert.Empty(afterRemoval.Responsibilities);
        Assert.Equal("reviewer", Assert.Single(reviewer.Responsibilities).Role);
    }

    [Fact]
    public async Task ShouldReassignOpenWorkExplicitlyGivenOwnershipChange()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var adHoc = new ControlCadence("ad_hoc", DueWithinDays: 10);
        await fixture.PlanAsync(cadence: adHoc);
        var performed = await fixture.AsAsync(fixture.OwnerUserId, fixture.Open("New hire batch", fixture.Today.AddDays(-2)));
        performed = await fixture.AsAsync(fixture.OwnerUserId, fixture.Attest(performed));
        var open = await fixture.AsAsync(fixture.OwnerUserId, fixture.Open("Contractor batch", fixture.Today.AddDays(-1)));
        var preview = await fixture.AsAsync(fixture.LeadUserId, new PreviewControlOperatingPlan(
            fixture.TenantId, fixture.ProgramId, fixture.ControlId, fixture.ControlVersionId,
            new OperatingHolder("member", fixture.BackupMemberId), null, fixture.ReviewerMemberId,
            adHoc, fixture.Today));

        // Act
        var plan = await fixture.PlanAsync(owner: new OperatingHolder("member",
            fixture.BackupMemberId), cadence: adHoc, effectiveFrom: fixture.Today);

        // Assert
        Assert.Equal(open.OccurrenceId, Assert.Single(preview.Reassignments).OccurrenceId);
        var reassignment = Assert.Single(plan.Reassignments!);
        Assert.Equal(open.OccurrenceId, reassignment.OccurrenceId);
        Assert.Equal(fixture.OwnerHolder, reassignment.From);
        var moved = await fixture.GetOccurrenceAsync(open.OccurrenceId);
        Assert.Equal(fixture.BackupMemberId, moved.Assignee.Id);
        var history = await fixture.GetOccurrenceAsync(performed.OccurrenceId);
        Assert.Equal(fixture.OwnerMemberId, history.Attestations[0].PerformedBy.Id);
        var plans = await fixture.GetPlansAsync();
        Assert.Equal("superseded", plans.History[0].Status);
        Assert.Equal(fixture.Today, plans.History[0].EffectiveUntil);
        await fixture.Scenario(fixture.OwnerUserId).When(fixture.Attest(moved), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Forbidden);
    }

    [Fact]
    public async Task ShouldStopFutureWorkAndKeepHistoryGivenRetiredControl()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync();
        var first = (await fixture.OccurrencesAsync())[0];
        await fixture.AsAsync(fixture.OwnerUserId, fixture.Attest(first));

        // Act
        await fixture.RetireControlAsync(fixture.Today.AddDays(-20));

        // Assert
        var occurrences = await fixture.OccurrencesAsync();
        Assert.All(occurrences, occurrence =>
            Assert.True(occurrence.PeriodStart < fixture.Today.AddDays(-20)));
        Assert.Single((await fixture.GetOccurrenceAsync(first.OccurrenceId)).Attestations);
        Assert.Empty(await fixture.BlockersAsync());
        await fixture.Scenario(fixture.LeadUserId).When(fixture.Propose(2), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);
    }

    [Fact]
    public async Task ShouldNotDiscloseGivenControlFromAnotherTenantOrProgram()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync();

        await fixture.Scenario(fixture.LeadUserId)
            // Act
            .When(new GetControlOperatingPlan(Uuid.CreateVersion4(), fixture.ProgramId,
                fixture.ControlId), TestContext.Current.CancellationToken)
            // Assert
            .ExpectFailure(RequestErrorKind.NotFound);
        await fixture.Scenario(fixture.LeadUserId)
            .When(new GetControlOperatingPlan(fixture.TenantId, Uuid.CreateVersion4(),
                fixture.ControlId), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.NotFound);
    }

    [Fact]
    public void ShouldDescribeCadenceInUserLanguageGivenEachKind()
    {
        // Arrange
        var quarterly = new ControlCadence("recurring", "quarterly", new DateOnly(2026, 1, 1), 15);
        var triggered = new ControlCadence("event_driven", Trigger: "a production change ships",
            DueWithinDays: 2);

        // Act
        var periods = ControlCadenceSchedule.Periods(quarterly, new DateOnly(2026, 1, 1), null,
            new DateOnly(2026, 12, 31)).ToArray();

        // Assert
        Assert.Equal("Every quarter starting 2026-01-01, due 15 days after the period ends",
            ControlCadenceSchedule.Describe(quarterly));
        Assert.Equal("Whenever a production change ships, due 2 days after the event",
            ControlCadenceSchedule.Describe(triggered));
        Assert.Equal("As needed (ad hoc)", ControlCadenceSchedule.Describe(new ControlCadence("ad_hoc")));
        Assert.Equal(4, periods.Length);
        Assert.Equal(new DateOnly(2026, 3, 31), periods[0].End);
        Assert.Equal(new DateOnly(2026, 4, 15), periods[0].DueOn);
    }
}
