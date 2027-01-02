using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Work.Readers;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Features.Controls.Readers;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Commands;
namespace Badger.Tests.Features.Work.Tests;

public sealed class FitzControlOperatingPlanWorkItemDirectoryTests
{
    [Fact]
    public async Task ShouldProjectPendingApprovalAndRemoveAfterApprovalGivenProposedPlan()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var plan = await fixture.ProposeAsync(0);
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = new FitzControlOperatingPlanWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<ControlReader>(),
                sourceScope.ServiceProvider.GetRequiredService<IImmutableContentStore>());
        var identity = new CheckpointIdentity(FitzControlOperatingPlanWorkItemDirectory.ProjectorName,
            EventStreamPattern.ForPattern(fixture.TenantId.ToString(), ControlOperatingPlan.Area));
        var proposedCheckpoint = new ProjectionCheckpoint(new EventCursor("plan-proposed"));
        var approvedCheckpoint = new ProjectionCheckpoint(new EventCursor("plan-approved"));

        // Act
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(identity,
                         ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(await ControlOperatingEvents.ProposedAsync(fixture.Content, plan), TestContext.Current.CancellationToken);
            await batch.CommitAsync(proposedCheckpoint, TestContext.Current.CancellationToken);
        }
        var pending = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            CancellationToken.None);
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(identity,
                         proposedCheckpoint), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(await ControlOperatingEvents.ApprovedAsync(fixture.Content, plan, plan.Revision + 1,
                fixture.ApproverMemberId, plan.ProposedAt.AddMinutes(1), []), TestContext.Current.CancellationToken);
            await batch.CommitAsync(approvedCheckpoint, TestContext.Current.CancellationToken);
        }
        var approved = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            CancellationToken.None);

        // Assert
        Assert.True(pending.IsSuccess);
        var item = Assert.Single(pending.Value);
        Assert.Equal(WorkSource.ControlOperatingPlanApproval, item.Kind);
        Assert.Equal(plan.PlanVersionId, item.SourceId);
        Assert.Equal(fixture.ControlId, item.ControlId);
        Assert.Equal("Approve operating plan for AC-OPS", item.Summary);
        Assert.Equal("A control operating plan is awaiting independent approval.", item.Reason);
        Assert.Equal("approve", item.NextAction);
        Assert.Equal($"/v1/controls/{fixture.ControlId}/operating-plan/proposals/{plan.PlanVersionId}/approvals",
            item.ActionPath);
        Assert.Equal(new OperatingHolder(OperatingAuthority.ProgramManagerHolder,
            fixture.ProgramId), item.Responsible);
        Assert.Contains(fixture.LeadMemberId, item.Excluded);
        Assert.Equal(plan.ProposedAt, item.CreatedAt);
        Assert.Equal(WorkSource.ControlOperatingPlanApprovalWorkItemId(fixture.TenantId, fixture.ProgramId,
            fixture.ControlId, plan.PlanVersionId), item.WorkItemId);
        Assert.True(approved.IsSuccess);
        Assert.Empty(approved.Value);
        Assert.Equal(2, await directory.LoadRevisionAsync(fixture.TenantId, ct: TestContext.Current.CancellationToken));
        Assert.Equal(approvedCheckpoint,
            await directory.LoadCheckpointAsync(fixture.TenantId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldOfferOnlyTheNewApprovalGivenProposalReplacesPendingPlan()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var plan = await fixture.ProposeAsync(0);
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = new FitzControlOperatingPlanWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<ControlReader>(),
                sourceScope.ServiceProvider.GetRequiredService<IImmutableContentStore>());
        var identity = new CheckpointIdentity(FitzControlOperatingPlanWorkItemDirectory.ProjectorName,
            EventStreamPattern.ForPattern(fixture.TenantId.ToString(), ControlOperatingPlan.Area));
        var replacement = plan with { PlanVersionId = Uuid.CreateVersion4(), Revision = plan.Revision + 1 };
        var replacing = await ControlOperatingEvents.ProposedAsync(fixture.Content, replacement) with
        {
            ReplacedPlanVersionId = plan.PlanVersionId,
        };

        // Act
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(identity,
                         ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(await ControlOperatingEvents.ProposedAsync(fixture.Content, plan), TestContext.Current.CancellationToken);
            await directory.ApplyAsync(replacing, TestContext.Current.CancellationToken);
            await batch.CommitAsync(new ProjectionCheckpoint(new EventCursor("plan-replaced")), TestContext.Current.CancellationToken);
        }
        var work = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(work.IsSuccess);
        Assert.Equal(replacement.PlanVersionId, Assert.Single(work.Value).SourceId);
    }

    [Fact]
    public async Task ShouldHideStaleApprovalGivenControlRetired()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var plan = await fixture.ProposeAsync(0);
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = new FitzControlOperatingPlanWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<ControlReader>(),
                sourceScope.ServiceProvider.GetRequiredService<IImmutableContentStore>());
        var identity = new CheckpointIdentity(FitzControlOperatingPlanWorkItemDirectory.ProjectorName,
            EventStreamPattern.ForPattern(fixture.TenantId.ToString(), ControlOperatingPlan.Area));
        var checkpoint = new ProjectionCheckpoint(new EventCursor("plan-proposed"));
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(identity,
                         ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(await ControlOperatingEvents.ProposedAsync(fixture.Content, plan), TestContext.Current.CancellationToken);
            await batch.CommitAsync(checkpoint, TestContext.Current.CancellationToken);
        }
        await fixture.RetireControlAsync(fixture.Today);

        // Act
        var work = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            CancellationToken.None);

        // Assert
        Assert.True(work.IsSuccess);
        Assert.Empty(work.Value);
    }

    [Fact]
    public async Task ShouldHideStaleApprovalGivenControlVersionChanged()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var plan = await fixture.ProposeAsync(0);
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = new FitzControlOperatingPlanWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<ControlReader>(),
                sourceScope.ServiceProvider.GetRequiredService<IImmutableContentStore>());
        var identity = new CheckpointIdentity(FitzControlOperatingPlanWorkItemDirectory.ProjectorName,
            EventStreamPattern.ForPattern(fixture.TenantId.ToString(), ControlOperatingPlan.Area));
        var stalePlan = plan with { ControlVersionId = Uuid.CreateVersion4() };

        // Act
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(identity,
                         ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(await ControlOperatingEvents.ProposedAsync(fixture.Content, stalePlan), TestContext.Current.CancellationToken);
            await batch.CommitAsync(new ProjectionCheckpoint(new EventCursor("stale-plan")), TestContext.Current.CancellationToken);
        }
        var work = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId,
            CancellationToken.None);

        // Assert
        Assert.True(work.IsSuccess);
        Assert.Empty(work.Value);
    }

    [Fact]
    public async Task ShouldIsolatePendingApprovalToItsTenantAndProgramGivenProposal()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var plan = await fixture.ProposeAsync(0);
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = new FitzControlOperatingPlanWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<ControlReader>(),
                sourceScope.ServiceProvider.GetRequiredService<IImmutableContentStore>());
        var identity = new CheckpointIdentity(FitzControlOperatingPlanWorkItemDirectory.ProjectorName,
            EventStreamPattern.ForPattern(fixture.TenantId.ToString(), ControlOperatingPlan.Area));
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(identity,
                         ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(await ControlOperatingEvents.ProposedAsync(fixture.Content, plan), TestContext.Current.CancellationToken);
            await batch.CommitAsync(new ProjectionCheckpoint(new EventCursor("plan-proposed")), TestContext.Current.CancellationToken);
        }

        // Act
        var otherProgram = await directory.LoadProgramAsync(fixture.TenantId,
            Uuid.CreateVersion4(), CancellationToken.None);
        var otherTenant = await directory.LoadProgramAsync(Uuid.CreateVersion4(), fixture.ProgramId,
            CancellationToken.None);

        // Assert
        Assert.True(otherProgram.IsSuccess);
        Assert.Empty(otherProgram.Value);
        Assert.True(otherTenant.IsSuccess);
        Assert.Empty(otherTenant.Value);
    }

    [Fact]
    public async Task ShouldRejectNoninitialPlanRevisionGivenFirstProposal()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var plan = await fixture.ProposeAsync(0);
        await using var sourceScope = fixture.Provider.CreateAsyncScope();
        var directory = new FitzControlOperatingPlanWorkItemDirectory(new InMemoryKvClient(),
            sourceScope.ServiceProvider.GetRequiredService<ControlReader>(),
                sourceScope.ServiceProvider.GetRequiredService<IImmutableContentStore>());
        var identity = new CheckpointIdentity(FitzControlOperatingPlanWorkItemDirectory.ProjectorName,
            EventStreamPattern.ForPattern(fixture.TenantId.ToString(), ControlOperatingPlan.Area));

        // Act
        await using var batch = await directory.BeginAsync(new ProjectionBatchContext(identity,
            ProjectionCheckpoint.Start), TestContext.Current.CancellationToken);

        // Assert
        var skipped = plan with { Revision = 2 };
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await directory.ApplyAsync(await ControlOperatingEvents.ProposedAsync(fixture.Content, skipped), TestContext.Current.CancellationToken));
    }
}
