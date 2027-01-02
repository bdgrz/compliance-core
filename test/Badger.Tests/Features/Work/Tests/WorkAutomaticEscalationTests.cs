using Badger.Features.Operations.Models;
using Badger.Features.Work.Aggregates;
using Badger.Features.Work.Events;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Queries;
using Badger.Features.Work.Readers;
using Badger.Features.Work.Services;
using Badger.Features.Programs.Readers;
using Badger.Features.Tenants.Readers;
using Badger.Features.Tenants.Contracts;
using Badger.Tests.Features.Operations.Tests;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Badger.Features.Programs.Models;
using Badger.Features.Tenants.Models;

namespace Badger.Tests.Features.Work.Tests;

public sealed class WorkAutomaticEscalationTests
{
    [Theory]
    [InlineData(0, false)]
    [InlineData(6, false)]
    [InlineData(7, true)]
    [InlineData(8, true)]
    public void ShouldRecordOnlyDueEscalationGivenSchedulerThreshold(int daysOverdue, bool expected)
    {
        // Arrange
        var owner = NewOwner();
        var today = new DateOnly(2026, 11, 4);
        var at = new DateTimeOffset(2026, 11, 4, 12, 0, 0, TimeSpan.Zero);

        // Act
        var result = owner.EscalateAutomatically(WorkItemAssignment.AutomaticEscalationId(owner.ProgramId, owner.WorkItemId),
            0, Uuid.CreateVersion4(), "corrective_action", today.AddDays(-daysOverdue), today, at);

        // Assert
        Assert.Equal(expected, result.IsSuccess && result.Value);
        Assert.Equal(expected, owner.Escalated);
        Assert.Equal(expected ? 1 : 0, owner.Revision);
        Assert.Null(owner.AssigneeMemberId);
        Assert.Equal(expected ? 1 : 0, new AggregateScenario<WorkItemAssignment>(owner).PendingEvents.Count);
    }

    [Fact]
    public void ShouldKeepOriginalFactGivenRepeatedAutomaticEscalation()
    {
        // Arrange
        var owner = NewOwner();
        var today = new DateOnly(2026, 11, 4);
        var at = new DateTimeOffset(2026, 11, 4, 12, 0, 0, TimeSpan.Zero);
        var id = WorkItemAssignment.AutomaticEscalationId(owner.ProgramId, owner.WorkItemId);
        Assert.True(owner.EscalateAutomatically(id, 0, Uuid.CreateVersion4(), "corrective_action", today.AddDays(-7), today, at).Value);
        var original = Assert.IsType<WorkItemAutomaticallyEscalated>(Assert.Single(new AggregateScenario<WorkItemAssignment>(owner).PendingEvents));

        // Act
        var retry = owner.EscalateAutomatically(id, 0, original.SourceId, original.SourceKind, original.DueOn, today.AddDays(1), at.AddDays(1));

        // Assert
        Assert.True(retry.IsSuccess);
        Assert.False(retry.Value);
        Assert.Same(original, Assert.Single(new AggregateScenario<WorkItemAssignment>(owner).PendingEvents));
        Assert.Equal(1, owner.Revision);
    }

    [Fact]
    public void ShouldRefuseWithoutFactGivenChangedOwningRevisionOrWrongCommandIdentity()
    {
        // Arrange
        var owner = NewOwner();
        var today = new DateOnly(2026, 11, 4);
        var at = new DateTimeOffset(2026, 11, 4, 12, 0, 0, TimeSpan.Zero);

        // Act
        var stale = owner.EscalateAutomatically(WorkItemAssignment.AutomaticEscalationId(owner.ProgramId, owner.WorkItemId),
            1, Uuid.CreateVersion4(), "corrective_action", today.AddDays(-7), today, at);
        var foreign = owner.EscalateAutomatically(Uuid.CreateVersion4(), 0, Uuid.CreateVersion4(),
            "corrective_action", today.AddDays(-7), today, at);

        // Assert
        Assert.False(stale.IsSuccess);
        Assert.False(foreign.IsSuccess);
        Assert.Empty(new AggregateScenario<WorkItemAssignment>(owner).PendingEvents);
        Assert.Equal(0, owner.Revision);
    }

    [Fact]
    public async Task ShouldPreserveRecordedAssigneeAndOneFactGivenRepeatedSchedulerPass()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        await fixture.PlanAsync(backup: new OperatingHolder("member", fixture.BackupMemberId));
        var item = Assert.Single((await fixture.AsAsync(fixture.OwnerUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId))).Items, value => value.DueOn <= fixture.Today.AddDays(-7));
        Assert.False(item.Escalated);
        await fixture.AsAsync(fixture.LeadUserId, new AssignWorkItem(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, item.WorkItemId, 0, fixture.BackupMemberId));

        // Act
        await RunAsync(fixture);
        await RunAsync(fixture);
        var detail = await fixture.AsAsync(fixture.LeadUserId,
            new GetWorkItem(fixture.TenantId, fixture.ProgramId, item.WorkItemId));

        // Assert
        Assert.True(detail.Item.Escalated);
        Assert.Equal("system", detail.Item.EscalatedBy);
        Assert.Equal(fixture.BackupMemberId, detail.Item.AssigneeMemberId);
        Assert.Equal(2, detail.Item.AssignmentRevision);
        Assert.Single(detail.History, value => value.Action == WorkItemAssignment.Escalate);
        Assert.Equal("system_process", detail.History[^1].By.Kind);
    }

    [Fact]
    public async Task ShouldEscalateLaterTenantGivenEarlierTenantCannotBeRead()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        await fixture.PlanAsync(backup: new OperatingHolder("member", fixture.BackupMemberId));
        var item = Assert.Single((await fixture.AsAsync(fixture.OwnerUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId))).Items, value => value.DueOn <= fixture.Today.AddDays(-7));
        var unreadable = Uuid.CreateVersion4();
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var sweep = new WorkEscalationSweep(new Tenants(unreadable, fixture.TenantId), new AllActive(),
            new Programs(unreadable, fixture.ProgramId), services.GetRequiredService<WorkQueueReader>(),
            services.GetRequiredService<IAggregateExecutor>(), services.GetRequiredService<TimeProvider>(),
            NullLogger<WorkEscalationSweep>.Instance);

        // Act
        await sweep.RunOnceAsync(TestContext.Current.CancellationToken);
        var detail = await fixture.AsAsync(fixture.LeadUserId,
            new GetWorkItem(fixture.TenantId, fixture.ProgramId, item.WorkItemId));

        // Assert
        Assert.True(detail.Item.Escalated);
        Assert.Equal("system", detail.Item.EscalatedBy);
    }

    [Fact]
    public async Task ShouldRunEscalationPassGivenWorkerStarted()
    {
        // Arrange
        var tenants = new Tenants();
        await using var hosted = new ServiceCollection()
            .AddScoped(_ => new WorkEscalationSweep(tenants, new AllActive(), new Programs(Uuid.Empty, Uuid.Empty),
                null!, null!, TimeProvider.System, NullLogger<WorkEscalationSweep>.Instance))
            .BuildServiceProvider();
        using var worker = new WorkEscalationWorker(hosted.GetRequiredService<IServiceScopeFactory>(), TimeProvider.System,
            NullLogger<WorkEscalationWorker>.Instance);

        // Act
        await worker.StartAsync(TestContext.Current.CancellationToken);
        var listed = await tenants.Listed.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        await worker.StopAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.True(listed);
    }

    sealed class Tenants(params Uuid[] tenantIds) : ITenantDirectoryReader
    {
        public TaskCompletionSource<bool> Listed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ValueTask<TenantView?> GetAsync(Uuid tenantId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public ValueTask<Page<TenantView>> ListAsync(int limit, string? cursor, CancellationToken ct = default)
        {
            Listed.TrySetResult(true);
            return ValueTask.FromResult(new Page<TenantView>(
                [.. tenantIds.Select(static id => new TenantView(id, "Acme", "acme"))], null));
        }
    }

    sealed class AllActive : ITenantActivity
    {
        public ValueTask<bool> IsActiveAsync(Uuid tenantId, CancellationToken ct = default) => ValueTask.FromResult(true);
    }

    sealed class Programs(Uuid unreadableTenantId, Uuid programId) : IProgramDirectoryReader
    {
        public ValueTask<ProgramView?> GetAsync(Uuid tenantId, Uuid requestedProgramId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public ValueTask<Page<ProgramView>> ListAsync(Uuid tenantId, int limit, string? cursor, CancellationToken ct = default) =>
            tenantId == unreadableTenantId
                ? throw new InvalidOperationException("The program directory of this tenant cannot be read.")
                : ValueTask.FromResult(new Page<ProgramView>([new ProgramView(tenantId, programId, "SOC 2", "readiness", "type_i", 1,
                    new ProgramPlan(null, null, null, null, null, null), programId, "Lead", DateTimeOffset.UnixEpoch, [])], null));

        public ValueTask<Page<ProgramRevisionView>?> ListRevisionsAsync(Uuid tenantId, Uuid requestedProgramId, int limit,
            string? cursor, CancellationToken ct = default) => throw new NotSupportedException();

        public ValueTask<ProgramRevisionView?> GetRevisionAsync(Uuid tenantId, Uuid requestedProgramId, long revision,
            CancellationToken ct = default) => throw new NotSupportedException();

        public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    internal static async Task RunAsync(OperationsFixture fixture)
    {
        await using var scope = fixture.Provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var sweep = new WorkEscalationSweep(services.GetRequiredService<ITenantDirectoryReader>(),
            services.GetRequiredService<ITenantActivity>(), services.GetRequiredService<IProgramDirectoryReader>(),
            services.GetRequiredService<WorkQueueReader>(), services.GetRequiredService<IAggregateExecutor>(),
            services.GetRequiredService<TimeProvider>(), NullLogger<WorkEscalationSweep>.Instance);
        await sweep.ProcessProgramAsync(fixture.TenantId, fixture.ProgramId, CancellationToken.None);
    }

    static WorkItemAssignment NewOwner() => new(Uuid.CreateVersion4(), Uuid.CreateVersion4(), Uuid.CreateVersion4());
}
