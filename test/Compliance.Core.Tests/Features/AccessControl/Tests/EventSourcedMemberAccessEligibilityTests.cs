using Bdgrz.Compliance.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Bdgrz.Compliance.Features.AccessControl.History;
using Bdgrz.Compliance.Features.AccessControl.Services;
using Bdgrz.Compliance.Tests.Features.Examinations.Tests;
using Bdgrz.Compliance.Tests.Features.Operations.Tests;
using Bdgrz.Compliance.Tests.Features.Programs.Tests;
using Bdgrz.Compliance.Tests.Features.Readiness.Tests;
using Bdgrz.Compliance.Tests.Features.Tenants.Tests;
using Bdgrz.Compliance.Tests.Features.Work.Tests;
using Bdgrz.Compliance.Features.AccessControl.Aggregates;
using Bdgrz.Compliance.Tests;
namespace Bdgrz.Compliance.Tests.Features.AccessControl.Tests;

public sealed class EventSourcedMemberAccessEligibilityTests
{
    [Fact]
    public async Task ShouldPropagateReaderFailureGivenUnrelatedInfrastructureError()
    {
        // Arrange
        var source = new EventSourcedMemberAccessEligibility(new FailingReader());

        // Act
        var error = await Record.ExceptionAsync(async () =>
            await source.IsEligibleAsync(Uuid.CreateVersion4(), Uuid.CreateVersion4(), TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        Assert.Equal("Store unavailable.", error.Message);
    }

    [Fact]
    public async Task ShouldDenyGivenSuspensionSourceEventBeforeMembershipProjection()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(new InMemoryEventStore());
        services.AddPortia();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var writer = scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
        var source = new EventSourcedMemberAccessEligibility(reader);
        var projected = new FixedMembershipDirectory(true);
        var member = new Member(tenantId, userId);
        Assert.True(member.Register().IsSuccess);
        await writer.SaveAsync(member, new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);
        Assert.True(await source.IsEligibleAsync(tenantId, userId, TestContext.Current.CancellationToken));

        // Act
        member = await reader.HydrateAsync(new Member(tenantId, userId), TestContext.Current.CancellationToken);
        Assert.True(member.Suspend(RbacIds.Member(tenantId, Uuid.CreateVersion4()),
            "Administrator", DateTimeOffset.UtcNow, "Access review.").IsSuccess);
        await writer.SaveAsync(member, new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);

        // Assert
        Assert.False((await projected.GetAsync(tenantId.ToString(), userId, TestContext.Current.CancellationToken))!.IsSuspended);
        Assert.False(await source.IsEligibleAsync(tenantId, userId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldDenyGuestGivenEndDatePassedBeforeMembershipProjection()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var expiresOn = new DateOnly(2026, 11, 30);
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 11, 30, 23, 59, 0,
            TimeSpan.Zero));
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(new InMemoryEventStore());
        services.AddPortia();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var writer = scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
        var source = new EventSourcedMemberAccessEligibility(reader, clock);
        var member = new Member(tenantId, userId);
        Assert.True(member.Register("guest", expiresOn, programIds: [Uuid.CreateVersion4()]).IsSuccess);
        await writer.SaveAsync(member, new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);
        Assert.True(await source.IsEligibleAsync(tenantId, userId, TestContext.Current.CancellationToken));
        Assert.NotNull(await source.GetMembershipEpisodeIdAsync(tenantId, member.Id, TestContext.Current.CancellationToken));

        // Act
        clock.SetUtcNow(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));

        // Assert
        Assert.False(await source.IsEligibleAsync(tenantId, userId, TestContext.Current.CancellationToken));
        Assert.Null(await source.GetMembershipEpisodeIdAsync(tenantId, member.Id, TestContext.Current.CancellationToken));
    }

    sealed class MutableTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        DateTimeOffset _utcNow = utcNow;

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void SetUtcNow(DateTimeOffset utcNow) => _utcNow = utcNow;
    }

    sealed class FailingReader : IAggregateReader
    {
        public ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate,
            CancellationToken ct = default) where TAggregate : Aggregate =>
            throw new InvalidOperationException("Store unavailable.");
    }
}
