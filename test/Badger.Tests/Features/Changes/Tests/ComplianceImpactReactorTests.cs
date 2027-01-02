using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Changes.Services;
using Badger.Features.Content.Contracts;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Changes.Aggregates;
using Badger.Features.Changes.Commands;
using Badger.Features.Changes.Events;
using Badger.Features.Changes.Reactors;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Commands;
namespace Badger.Tests.Features.Changes.Tests;

public sealed class ComplianceImpactReactorTests
{
    static readonly DateTimeOffset Now = new(2026, 10, 19, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ShouldAdvanceCheckpointGivenSupersededSourceEventAnswer()
    {
        // Arrange
        var content = ChangeSeeds.Content();
        var trigger = await AssessedTriggerAsync(content);
        var scenario = Scenario(trigger);
        TypedReactionBus.FailWith<LinkImpactReviewWork>(scenario, ImpactReactionOutcomes.Superseded);
        var checkpoints = new InMemoryProjectionCheckpointStore();
        var reactor = new LinkImpactReviewWorkReactor(TypedReactionBus.For(scenario), content);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        // Act
        await CheckpointedReactor.RunAsync(reactor, checkpoints, LinkImpactReviewWorkReactor.WorkloadName, Source(trigger), trigger,
            deadline.Token);
        var after = await checkpoints.LoadAsync(Identity(trigger), TestContext.Current.CancellationToken);

        // Assert
        Assert.Single(TypedReactionBus.Sent(scenario).OfType<LinkImpactReviewWork>());
        Assert.NotEqual(ProjectionCheckpoint.Start, after);
    }

    [Fact]
    public async Task ShouldAdvanceCheckpointGivenNotIndependentAnswer()
    {
        // Arrange
        var content = ChangeSeeds.Content();
        var trigger = await AssessedTriggerAsync(content);
        var scenario = Scenario(trigger);
        TypedReactionBus.FailWith<LinkImpactReviewWork>(scenario, ImpactReactionOutcomes.NotIndependent);
        var checkpoints = new InMemoryProjectionCheckpointStore();
        var reactor = new LinkImpactReviewWorkReactor(TypedReactionBus.For(scenario), content);

        // Act
        await CheckpointedReactor.RunAsync(reactor, checkpoints, LinkImpactReviewWorkReactor.WorkloadName, Source(trigger), trigger,
            TestContext.Current.CancellationToken);

        // Assert
        Assert.NotEqual(ProjectionCheckpoint.Start, await checkpoints.LoadAsync(Identity(trigger),
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldKeepCheckpointAndReplayGivenTransientDependencyLag()
    {
        // Arrange
        var content = ChangeSeeds.Content();
        var trigger = await AssessedTriggerAsync(content);
        var scenario = Scenario(trigger);
        TypedReactionBus.FailWith<LinkImpactReviewWork>(scenario, ImpactReactionOutcomes.NotReady("The review work is not visible yet."));
        var checkpoints = new InMemoryProjectionCheckpointStore();
        var reactor = new LinkImpactReviewWorkReactor(TypedReactionBus.For(scenario), content);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        // Act
        var failure = await Assert.ThrowsAsync<ProcessorFailureException>(
            () => CheckpointedReactor.RunAsync(reactor, checkpoints, LinkImpactReviewWorkReactor.WorkloadName, Source(trigger), trigger,
                deadline.Token));
        var identity = Identity(trigger);
        var before = await checkpoints.LoadAsync(identity, deadline.Token);
        TypedReactionBus.Succeed<LinkImpactReviewWork>(scenario);
        await CheckpointedReactor.RunAsync(reactor, checkpoints, LinkImpactReviewWorkReactor.WorkloadName, Source(trigger), trigger,
            deadline.Token);
        var afterRecovery = await checkpoints.LoadAsync(identity, TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(failure.InnerException);
        Assert.True(failure.Error!.IsTransient);
        Assert.Equal(ProjectionCheckpoint.Start, before);
        Assert.NotEqual(ProjectionCheckpoint.Start, afterRecovery);
        Assert.Equal(2, TypedReactionBus.Sent(scenario).OfType<LinkImpactReviewWork>().Count());
    }

    [Fact]
    public void ShouldDistinguishSupersessionFromLagGivenDecisionAgainstRetainedAssessments()
    {
        // Arrange
        var assessedAt = Now.AddHours(-2);

        // Act
        var current = ImpactReactionOutcomes.ClassifyDecision(2, 2, true, false, Now, assessedAt);
        var replaced = ImpactReactionOutcomes.ClassifyDecision(1, 2, true, false, Now, assessedAt);
        var decided = ImpactReactionOutcomes.ClassifyDecision(2, 2, true, true, Now, assessedAt);
        var older = ImpactReactionOutcomes.ClassifyDecision(2, 2, true, false, assessedAt.AddMinutes(-1), assessedAt);
        var lag = ImpactReactionOutcomes.ClassifyDecision(3, 2, false, false, Now, assessedAt);

        // Assert
        Assert.Null(current);
        Assert.Equal(ImpactReactionOutcomes.Superseded, replaced);
        Assert.Equal(ImpactReactionOutcomes.Superseded, decided);
        Assert.Equal(ImpactReactionOutcomes.Superseded, older);
        Assert.True(lag!.IsTransient);
        Assert.False(ImpactReactionOutcomes.Superseded.IsTransient);
    }

    static CheckpointIdentity Identity(SignificantChangeImpactAssessed trigger) =>
        new CheckpointIdentity(LinkImpactReviewWorkReactor.WorkloadName, EventStreamPattern.ForTenant())
            .BindTenant(new TenantId(trigger.TenantId.ToString()));

    static ReactorScenario Scenario(SignificantChangeImpactAssessed trigger) =>
        new ReactorScenario(new TenantId(trigger.TenantId.ToString())).GivenStream(Source(trigger), trigger);

    static EventStreamAddress Source(SignificantChangeImpactAssessed trigger) =>
        new SignificantChange(trigger.TenantId, trigger.Header.ProgramId, trigger.SubjectId).Stream;

    static async ValueTask<SignificantChangeImpactAssessed> AssessedTriggerAsync(IImmutableContentStore content)
    {
        var tenantId = Uuid.CreateVersion4();
        var change = ComplianceImpactReactionHandlerTests.AssessedChange(tenantId, Uuid.CreateVersion4(),
            Uuid.CreateVersion4(), RbacIds.Member(tenantId, Uuid.CreateVersion4()), Now, [Uuid.CreateVersion4()]);
        var owner = await ChangeSeeds.OwnerAsync(content, change);
        return new AggregateScenario<SignificantChange>(owner).PendingEvents.OfType<SignificantChangeImpactAssessed>()
            .Single();
    }
}
