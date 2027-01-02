using Badger.Features.AccessControl.Services;
using Badger.Features.AccessControl.Models;
using Badger.Features.Work.Aggregates;
using Badger.Features.Work.Models;
using Badger.Features.Work.Processes;
using Badger.Features.Work.Readers;
using Badger.Features.Operations.Models;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Badger.Tests.Features.Work.Tests;

public sealed class WeeklyWorkDigestProcessorTests
{
    static readonly DateOnly Week = new(2026, 10, 12);
    static readonly DateTimeOffset At = new(2026, 10, 12, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldNeverResendAndStillSendNextWeekGivenUnknownTransportOutcome(bool throws)
    {
        // Arrange
        await using var fixture = new Fixture();
        fixture.Delivery.Respond = attempt => attempt > 1
            ? new WorkDigestTransportOutcome(WorkDigestTransportOutcomeKind.Accepted)
            : throws
                ? throw new IOException("Ambiguous transport outcome")
                : new WorkDigestTransportOutcome(WorkDigestTransportOutcomeKind.Unknown, "transport_ambiguous");

        // Act
        await fixture.PassAsync(At, TestContext.Current.CancellationToken);
        await fixture.PassAsync(At.AddMinutes(6), TestContext.Current.CancellationToken);
        await fixture.PassAsync(At.AddMinutes(12), TestContext.Current.CancellationToken);
        await fixture.PassAsync(At.AddDays(6).AddHours(12), TestContext.Current.CancellationToken);
        var sentInFirstWeek = fixture.Delivery.Messages.Count;
        await fixture.PassAsync(At.AddDays(7), TestContext.Current.CancellationToken);
        var first = await fixture.ReadAsync(Week);
        var next = await fixture.ReadAsync(Week.AddDays(7));

        // Assert
        Assert.Equal(1, sentInFirstWeek);
        Assert.Equal(WeeklyWorkDigest.Unknown, first.Status);
        Assert.Equal("transport_ambiguous", first.FailureCode);
        Assert.Equal(1, first.Attempts);
        Assert.Null(first.NextAttemptAt);
        Assert.Equal(WeeklyWorkDigest.Sent, next.Status);
        Assert.Equal([first.MessageId, next.MessageId], fixture.Delivery.Messages);
    }

    [Fact]
    public async Task ShouldRecordUnknownWithoutResendingGivenWorkerInterruptedDuringSend()
    {
        // Arrange
        await using var fixture = new Fixture();
        using var stopping = new CancellationTokenSource();
        fixture.Delivery.Respond = _ =>
        {
            stopping.Cancel();
            throw new OperationCanceledException(stopping.Token);
        };

        // Act
        var failure = await Record.ExceptionAsync(() => fixture.PassAsync(At, stopping.Token));
        var interrupted = await fixture.ReadAsync(Week);
        await fixture.PassAsync(At.AddMinutes(4), TestContext.Current.CancellationToken);
        await fixture.PassAsync(At.AddMinutes(10), TestContext.Current.CancellationToken);
        await fixture.PassAsync(At.AddMinutes(16), TestContext.Current.CancellationToken);
        var recovered = await fixture.ReadAsync(Week);

        // Assert
        Assert.IsAssignableFrom<OperationCanceledException>(failure);
        Assert.Equal(WeeklyWorkDigest.InFlight, interrupted.Status);
        Assert.Equal(WeeklyWorkDigest.Unknown, recovered.Status);
        Assert.Equal("worker_interrupted", recovered.FailureCode);
        Assert.Equal(1, recovered.Attempts);
        Assert.Single(fixture.Delivery.Messages);
    }

    [Fact]
    public async Task ShouldSendOnceAfterRetryDelayGivenSourceUnavailableBeforeAnySend()
    {
        // Arrange
        await using var fixture = new Fixture();
        fixture.Content.UnavailableOnCall = 2;

        // Act
        await fixture.PassAsync(At, TestContext.Current.CancellationToken);
        var held = await fixture.ReadAsync(Week);
        var sentBeforeRetry = fixture.Delivery.Messages.Count;
        await fixture.PassAsync(At.AddMinutes(5), TestContext.Current.CancellationToken);
        var sent = await fixture.ReadAsync(Week);

        // Assert
        Assert.Equal(0, sentBeforeRetry);
        Assert.Equal(WeeklyWorkDigest.RetryPending, held.Status);
        Assert.Equal("source_unavailable_before_send", held.FailureCode);
        Assert.Equal(At.AddMinutes(5), held.NextAttemptAt);
        Assert.Equal(WeeklyWorkDigest.Sent, sent.Status);
        Assert.Equal(sent.MessageId, Assert.Single(fixture.Delivery.Messages));
    }

    [Fact]
    public async Task ShouldReserveAttemptBeforeSendingAndNeverResendGivenAcceptedDigest()
    {
        // Arrange
        await using var fixture = new Fixture();
        var statusAtSend = "";
        fixture.Delivery.BeforeResult = async () => statusAtSend = (await fixture.ReadAsync(Week)).Status;

        // Act
        await fixture.PassAsync(At, TestContext.Current.CancellationToken);
        await fixture.PassAsync(At.AddHours(1), TestContext.Current.CancellationToken);
        var sent = await fixture.ReadAsync(Week);

        // Assert
        Assert.Equal(WeeklyWorkDigest.InFlight, statusAtSend);
        Assert.Equal(WeeklyWorkDigest.Sent, sent.Status);
        Assert.Equal(1, sent.Attempts);
        Assert.Equal(sent.MessageId, Assert.Single(fixture.Delivery.Messages));
    }

    [Fact]
    public async Task ShouldKeepLaterAttemptGivenDelayedResultOfAnEarlierRejectedAttempt()
    {
        // Arrange
        await using var fixture = new Fixture();
        fixture.Delivery.BeforeResult = async () =>
        {
            // Another worker records a definite rejection and starts the next attempt before this result returns.
            await fixture.ChangeAsync(Week, digest => digest.RecordTransientRejection(At.AddMinutes(1), 3, TimeSpan.FromMinutes(5)));
            await fixture.ChangeAsync(Week, digest => digest.StartAttempt(At.AddMinutes(6)));
            fixture.SetClock(At.AddMinutes(7));
        };

        // Act
        await fixture.PassAsync(At, TestContext.Current.CancellationToken);
        var current = await fixture.ReadAsync(Week);

        // Assert
        Assert.Single(fixture.Delivery.Messages);
        Assert.Equal(WeeklyWorkDigest.InFlight, current.Status);
        Assert.Equal(2, current.Attempts);
        Assert.Equal(At.AddMinutes(6), current.LastAttemptAt);
    }

    [Fact]
    public async Task ShouldNeverSendGivenClaimCommittedButAppendResponseWasLost()
    {
        // Arrange
        await using var fixture = new Fixture(static inner => new CommitThenFailOnceExecutor(inner));
        fixture.SetClock(At);
        await fixture.ChangeAsync(Week, digest => digest.Schedule(new WorkDigestScheduleWindow(Week, "UTC", At),
            TimeSpan.FromDays(1), At));

        // Act
        await fixture.PassAsync(At, TestContext.Current.CancellationToken);
        await fixture.PassAsync(At, TestContext.Current.CancellationToken);
        var claimed = await fixture.ReadAsync(Week);
        await fixture.PassAsync(At.AddMinutes(4), TestContext.Current.CancellationToken);
        var recovered = await fixture.ReadAsync(Week);

        // Assert
        Assert.Empty(fixture.Delivery.Messages);
        Assert.Equal(WeeklyWorkDigest.InFlight, claimed.Status);
        Assert.Equal(WeeklyWorkDigest.Unknown, recovered.Status);
        Assert.Equal("worker_interrupted", recovered.FailureCode);
        Assert.Equal(1, recovered.Attempts);
    }

    [Theory]
    [InlineData(false, "retry_exhausted", "retry_window_expired")]
    [InlineData(true, "unknown", "worker_interrupted")]
    public async Task ShouldEndEarlierWeekGivenItWasStillOpenWhenTheNextWeekStarts(bool attempted, string status, string reason)
    {
        // Arrange
        await using var fixture = new Fixture();
        fixture.SetClock(At);
        await fixture.ChangeAsync(Week, digest => digest.Schedule(new WorkDigestScheduleWindow(Week, "UTC", At),
            TimeSpan.FromDays(6), At) && (!attempted || digest.StartAttempt(At)));

        // Act
        await fixture.PassAsync(At.AddDays(7), TestContext.Current.CancellationToken);
        var earlier = await fixture.ReadAsync(Week);
        var next = await fixture.ReadAsync(Week.AddDays(7));

        // Assert
        Assert.Equal(status, earlier.Status);
        Assert.Equal(reason, earlier.FailureCode);
        Assert.Equal(WeeklyWorkDigest.Sent, next.Status);
        Assert.Equal(next.MessageId, Assert.Single(fixture.Delivery.Messages));
    }

    [Fact]
    public async Task ShouldNotBackfillEarlierWeekGivenTimeZoneChangeAcrossTheWeekBoundary()
    {
        // Arrange
        await using var fixture = new Fixture();
        var now = new DateTimeOffset(2026, 10, 11, 19, 5, 0, TimeSpan.Zero);
        fixture.SetClock(now);
        await fixture.UseTimeZoneAsync("Pacific/Kiritimati");

        // Act
        await fixture.PassAsync(now, TestContext.Current.CancellationToken);
        await fixture.UseTimeZoneAsync("Pacific/Honolulu");
        await fixture.PassAsync(now, TestContext.Current.CancellationToken);
        var claimed = await fixture.ReadAsync(Week);
        var earlier = await fixture.ReadAsync(Week.AddDays(-7));

        // Assert
        Assert.Equal(WeeklyWorkDigest.Sent, claimed.Status);
        Assert.Equal(WeeklyWorkDigest.NotScheduled, earlier.Status);
        Assert.Single(fixture.Delivery.Messages);
    }

    sealed record Mutation : IRequest;

    sealed class Fixture : IAsyncDisposable
    {
        readonly Uuid _tenant = Uuid.CreateVersion4();
        readonly Uuid _user = Uuid.CreateVersion4();
        Uuid Member => RbacIds.Member(_tenant, _user);
        readonly MutableClock _clock = new(At);
        readonly ServiceProvider _provider;
        readonly AsyncServiceScope _scope;
        readonly IAggregateReader _reader;
        readonly WeeklyWorkDigestProcessor _processor;
        readonly IAggregateExecutor _executor;
        public ReadyContent Content { get; } = new();
        public RecordingDelivery Delivery { get; } = new();

        public Fixture(Func<IAggregateExecutor, IAggregateExecutor>? executor = null)
        {
            var events = new InMemoryEventStore();
            var settings = new WorkDigestDeliverySettings("https://app.example",
                "/tenants/{tenant_id}/{tenant_slug}/programs/{program_id}/work/{work_item_id}",
                3, TimeSpan.FromMinutes(5), TimeSpan.FromDays(6), TimeSpan.FromMinutes(3), TimeSpan.FromMinutes(1));
            var services = new ServiceCollection();
            services.AddSingleton<IEventStore>(events);
            services.AddSingleton<IDomainEventReader>(events);
            services.AddPortia();
            _provider = services.BuildServiceProvider();
            _scope = _provider.CreateAsyncScope();
            _reader = _scope.ServiceProvider.GetRequiredService<IAggregateReader>();
            _executor = _scope.ServiceProvider.GetRequiredService<IAggregateExecutor>();
            _processor = new WeeklyWorkDigestProcessor(_reader, executor?.Invoke(_executor) ?? _executor, Content, Delivery, settings, _clock);
        }

        public async Task PassAsync(DateTimeOffset now, CancellationToken ct = default)
        {
            _clock.Set(now);
            await _processor.ProcessMemberAsync(_tenant, _user, tenantActive: true, memberActive: true, ct);
        }

        public async Task<WorkDigestDispatchStatusView> ReadAsync(DateOnly week) =>
            (await _reader.HydrateAsync(new WeeklyWorkDigest(_tenant, Member, week))).Read();

        public void SetClock(DateTimeOffset now) => _clock.Set(now);

        /// <summary>Another worker changes the same member-week.</summary>
        public Task ChangeAsync(DateOnly week, Func<WeeklyWorkDigest, bool> change) =>
            CommitAsync(new WeeklyWorkDigest(_tenant, Member, week), change);

        public Task UseTimeZoneAsync(string timeZoneId) =>
            CommitAsync(new WorkDigestPreference(_tenant, Member), preference =>
            {
                preference.Set(true, timeZoneId, ActorReference.ForMember(Member, "member"), _clock.GetUtcNow());
                return true;
            });

        async Task CommitAsync<TAggregate>(TAggregate owner, Func<TAggregate, bool> change) where TAggregate : Aggregate
        {
            var result = await _executor.ExecuteAsync(owner, current =>
            {
                Assert.True(change(current));
                return AggregateOutcome.Commit(Result.Success);
            }, new Cntryl.Portia.RequestContext<Mutation>(new Mutation(), RequestActor.System));
            Assert.True(result.IsSuccess, result.Error?.Message);
        }

        public async ValueTask DisposeAsync()
        {
            await _scope.DisposeAsync();
            await _provider.DisposeAsync();
        }
    }

    sealed class MutableClock(DateTimeOffset now) : TimeProvider
    {
        DateTimeOffset _now = now;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Set(DateTimeOffset now) => _now = now;
    }

    sealed class ReadyContent : IWorkDigestContentReader
    {
        int _calls;
        public int UnavailableOnCall { get; set; }
        public ValueTask<WorkDigestContentRead> ReadAsync(Uuid tenantId, Uuid userId,
            WorkDigestDispatchStatusView dispatch, CancellationToken ct) =>
            ValueTask.FromResult(++_calls == UnavailableOnCall
                ? WorkDigestContentRead.Unavailable()
                : WorkDigestContentRead.Ready(new WorkDigestDeliveryMessage(dispatch.MessageId, "member@example.test",
                    "Digest", "One assigned item.", [Uuid.CreateVersion4()])));
    }

    sealed class RecordingDelivery : IWorkDigestDelivery
    {
        public List<Uuid> Messages { get; } = [];
        public Func<Task> BeforeResult { get; set; } = static () => Task.CompletedTask;
        public Func<int, WorkDigestTransportOutcome> Respond { get; set; } =
            static _ => new WorkDigestTransportOutcome(WorkDigestTransportOutcomeKind.Accepted);

        public async ValueTask<WorkDigestTransportOutcome> SendAsync(Uuid tenantId, WorkDigestDeliveryMessage message,
            CancellationToken ct)
        {
            Messages.Add(message.MessageId);
            await BeforeResult();
            return Respond(Messages.Count);
        }
    }
}
