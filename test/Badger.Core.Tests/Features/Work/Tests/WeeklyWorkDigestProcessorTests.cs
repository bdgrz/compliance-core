using Badger.Features.AccessControl.Services;
using Badger.Features.AccessControl.Models;
using Badger.Features.Work.Aggregates;
using Badger.Features.Work.Models;
using Badger.Features.Work.Processes;
using Badger.Features.Work.Readers;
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
        Assert.Equal(WorkDigestDispatch.Unknown, first.Status);
        Assert.Equal("transport_ambiguous", first.FailureCode);
        Assert.Equal(1, first.Attempts);
        Assert.Null(first.NextAttemptAt);
        Assert.Equal(WorkDigestDispatch.Sent, next.Status);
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
        Assert.Equal(WorkDigestDispatch.InFlight, interrupted.Status);
        Assert.Equal(WorkDigestDispatch.Unknown, recovered.Status);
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
        Assert.Equal(WorkDigestDispatch.RetryPending, held.Status);
        Assert.Equal("source_unavailable_before_send", held.FailureCode);
        Assert.Equal(At.AddMinutes(5), held.NextAttemptAt);
        Assert.Equal(WorkDigestDispatch.Sent, sent.Status);
        Assert.Equal(sent.MessageId, Assert.Single(fixture.Delivery.Messages));
    }

    sealed class Fixture : IAsyncDisposable
    {
        readonly Uuid _tenant = Uuid.CreateVersion4();
        readonly Uuid _user = Uuid.CreateVersion4();
        readonly MutableClock _clock = new(At);
        readonly ServiceProvider _provider;
        readonly AsyncServiceScope _scope;
        readonly IAggregateReader _reader;
        readonly WeeklyWorkDigestProcessor _processor;
        public ReadyContent Content { get; } = new();
        public RecordingDelivery Delivery { get; } = new();

        public Fixture()
        {
            var events = new InMemoryEventStore();
            var settings = new WorkDigestDeliverySettings("https://app.example",
                "/tenants/{tenant_id}/{tenant_slug}/programs/{program_id}/work/{work_item_id}",
                3, TimeSpan.FromMinutes(5), TimeSpan.FromDays(6), TimeSpan.FromMinutes(3), TimeSpan.FromMinutes(1));
            var services = new ServiceCollection();
            services.AddSingleton<IEventStore>(events);
            services.AddSingleton<IDomainEventReader>(events);
            services.AddSingleton(settings);
            services.AddPortia();
            services.AddVerifiedWorkDigestReader();
            _provider = services.BuildServiceProvider();
            _scope = _provider.CreateAsyncScope();
            _reader = _scope.ServiceProvider.GetRequiredService<IAggregateReader>();
            _processor = new WeeklyWorkDigestProcessor(_reader,
                _scope.ServiceProvider.GetRequiredService<IAggregateExecutor>(), Content, Delivery, settings, _clock);
        }

        public async Task PassAsync(DateTimeOffset now, CancellationToken ct = default)
        {
            _clock.Set(now);
            await _processor.ProcessMemberAsync(_tenant, _user, tenantActive: true, memberActive: true, ct);
        }

        public async Task<WorkDigestDispatchStatusView> ReadAsync(DateOnly week) =>
            (await _reader.HydrateAsync(WeeklyWorkDigest.ForDelivery(_tenant, RbacIds.Member(_tenant, _user), week))).ReadDelivery();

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
        public Func<int, WorkDigestTransportOutcome> Respond { get; set; } =
            static _ => new WorkDigestTransportOutcome(WorkDigestTransportOutcomeKind.Accepted);

        public ValueTask<WorkDigestTransportOutcome> SendAsync(Uuid tenantId, WorkDigestDeliveryMessage message,
            CancellationToken ct)
        {
            Messages.Add(message.MessageId);
            return ValueTask.FromResult(Respond(Messages.Count));
        }
    }
}
