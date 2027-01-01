using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Cntryl.Portia;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Badger.Features.AccessControl.Models;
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
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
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
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Retention.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Incidents.Commands;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Events;
using Badger.Tests;
namespace Badger.Tests.Features.Tenants.Tests;

public sealed class TenantDirectoryNotifierCompositionTests
{
    [Fact]
    public async Task ShouldWakeTenantDiscoveryOnCommittedEventGivenNotifierBackedEventStore()
    {
        // Arrange
        var events = new TenantLifecycleReader();
        await using var provider = Compose(events, registerEventStore: true);
        var directory = provider.GetRequiredService<ITenantDirectory>();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await using var changes = directory.WatchAsync(cancellation.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        var nextChange = changes.MoveNextAsync().AsTask();

        try
        {
            await events.InitialEmptyRead.Task.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
            var subscribedPattern = await events.SubscriptionStarted.Task.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
            Assert.Equal(EventStreamPattern.ForPattern("bdgrz", "tenants"), subscribedPattern);

            // Act
            var tenantId = Uuid.CreateVersion4();
            await events.AppendAsync(new EventStreamAddress("bdgrz", "tenants", "tenant"), 0,
                [new TenantRegistered(tenantId, Uuid.CreateVersion4(), "Acme", "acme")], TestContext.Current.CancellationToken);
            var moved = await nextChange.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);

            // Assert
            Assert.True(moved);
            Assert.Equal(TenantLifecycleChangeKind.Added, changes.Current.Kind);
            Assert.Equal(new TenantId(tenantId.ToString()), changes.Current.TenantId);
        }
        finally
        {
            cancellation.Cancel();
            try
            {
                await nextChange;
            }
            catch (OperationCanceledException)
            {
                // Expected when a missing notifier leaves the watcher on its polling backstop.
            }
        }
    }

    [Fact]
    public async Task ShouldDiscoverTenantWithinPollingBackstopGivenNoNotifierRegistered()
    {
        // Arrange
        var events = new TenantLifecycleReader();
        using var clock = new ManualTimeProvider();
        await using var provider = Compose(events, registerEventStore: false, timeProvider: clock);
        var directory = provider.GetRequiredService<ITenantDirectory>();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await using var changes = directory.WatchAsync(cancellation.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        var nextChange = changes.MoveNextAsync().AsTask();

        try
        {
            await events.InitialEmptyRead.Task.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
            await clock.TimerScheduled.Task.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);

            // Act
            var tenantId = Uuid.CreateVersion4();
            events.Register(tenantId);
            clock.Advance(TimeSpan.FromSeconds(1));
            Assert.Equal(1, clock.TimerFires);
            var moved = await nextChange.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);

            // Assert
            Assert.True(moved);
            Assert.Equal(TenantLifecycleChangeKind.Added, changes.Current.Kind);
            Assert.Equal(new TenantId(tenantId.ToString()), changes.Current.TenantId);
        }
        finally
        {
            cancellation.Cancel();
            try
            {
                await nextChange;
            }
            catch (OperationCanceledException)
            {
                // Expected when disposing the watcher after a successful change.
            }
        }
    }

    static ServiceProvider Compose(TenantLifecycleReader events, bool registerEventStore,
        TimeProvider? timeProvider = null)
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
                ["Fitz:ApplicationName"] = "compliance",
                ["Cassie:ConnectionString"] = "Host=127.0.0.1;Port=1;Database=postgres;Username=root;Password=test",
            })
            .Build();
        _ = services.AddCompliance(configuration);
        services.RemoveAll<IDomainEventReader>();
        services.RemoveAll<IDomainEventNotifier>();
        services.RemoveAll<IEventStore>();
        services.AddSingleton<IDomainEventReader>(events);
        if (registerEventStore)
            services.AddSingleton<IEventStore>(events);
        if (timeProvider is not null)
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton(timeProvider);
        }
        return services.BuildServiceProvider();
    }

    sealed class TenantLifecycleReader : IEventStore, IDomainEventNotifier
    {
        readonly object _gate = new();
        readonly Channel<bool> _commits = Channel.CreateUnbounded<bool>();
        DomainEventRecord? _record;

        public TaskCompletionSource<EventStreamPattern> SubscriptionStarted { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource<bool> InitialEmptyRead { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Register(Uuid tenantId)
        {
            var registered = new TenantRegistered(tenantId, Uuid.CreateVersion4(), "Acme", "acme");
            lock (_gate)
            {
                _record = new DomainEventRecord(new EventStreamAddress("bdgrz", "tenants", "tenant"),
                    registered, 0, new EventCursor("registered"));
            }
        }

        public ValueTask AppendAsync(EventStreamAddress stream, ulong expectedStreamPosition,
            IReadOnlyList<DomainEvent> events, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            if (events is not [TenantRegistered registered])
                throw new ArgumentException("The lifecycle test store accepts one registration event.", nameof(events));
            lock (_gate)
                _record = new DomainEventRecord(stream, registered, expectedStreamPosition,
                    new EventCursor("registered"));
            _ = _commits.Writer.TryWrite(true);
            return ValueTask.CompletedTask;
        }

        public async IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamAddress stream,
            ulong fromOffset, [EnumeratorCancellation] CancellationToken ct)
        {
            await Task.CompletedTask;
            yield break;
        }

        public async IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamPattern pattern,
            EventCursor after, [EnumeratorCancellation] CancellationToken ct)
        {
            DomainEventRecord? record;
            lock (_gate)
                record = after == EventCursor.Start ? _record : null;

            if (record is null)
            {
                InitialEmptyRead.TrySetResult(true);
                yield break;
            }

            await Task.CompletedTask;
            yield return record;
        }

        public ValueTask<IDomainEventSubscription> SubscribeAsync(EventStreamPattern pattern,
            CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            SubscriptionStarted.TrySetResult(pattern);
            return ValueTask.FromResult<IDomainEventSubscription>(new TestSubscription(_commits));
        }

        sealed class TestSubscription(Channel<bool> commits) : IDomainEventSubscription
        {
            public async ValueTask WaitAsync(CancellationToken ct = default) =>
                _ = await commits.Reader.ReadAsync(ct);

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    sealed class ManualTimeProvider : TimeProvider, IDisposable
    {
        readonly object _gate = new();
        readonly List<ManualTimer> _timers = [];
        long _timestampTicks;
        int _timerFires;

        public TaskCompletionSource<bool> TimerScheduled { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public int TimerFires => Volatile.Read(ref _timerFires);

        public override DateTimeOffset GetUtcNow() =>
            DateTimeOffset.UnixEpoch.AddTicks(GetTimestamp());

        public override long GetTimestamp() => Interlocked.Read(ref _timestampTicks);

        public override ITimer CreateTimer(TimerCallback callback, object? state,
            TimeSpan dueTime, TimeSpan period)
        {
            var timer = new ManualTimer(this, callback, state);
            lock (_gate)
                _timers.Add(timer);
            _ = timer.Change(dueTime, period);
            TimerScheduled.TrySetResult(true);
            return timer;
        }

        public void Advance(TimeSpan duration)
        {
            _ = Interlocked.Add(ref _timestampTicks, duration.Ticks);
            ManualTimer[] timers;
            lock (_gate)
                timers = [.. _timers];
            var now = GetTimestamp();
            foreach (var timer in timers)
                timer.FireIfDue(now);
        }

        public void Dispose()
        {
            ManualTimer[] timers;
            lock (_gate)
                timers = [.. _timers];
            foreach (var timer in timers)
                timer.Dispose();
        }

        void Remove(ManualTimer timer)
        {
            lock (_gate)
                _ = _timers.Remove(timer);
        }

        void RecordTimerFire() => _ = Interlocked.Increment(ref _timerFires);

        sealed class ManualTimer(ManualTimeProvider owner, TimerCallback callback, object? state) : ITimer
        {
            readonly object _gate = new();
            long _dueTimestamp = long.MaxValue;
            long _periodTicks;
            bool _disposed;

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                lock (_gate)
                {
                    if (_disposed)
                        return false;
                    _dueTimestamp = dueTime == Timeout.InfiniteTimeSpan
                        ? long.MaxValue
                        : checked(owner.GetTimestamp() + dueTime.Ticks);
                    _periodTicks = period == Timeout.InfiniteTimeSpan || period <= TimeSpan.Zero
                        ? 0
                        : period.Ticks;
                    return true;
                }
            }

            public void FireIfDue(long now)
            {
                lock (_gate)
                {
                    if (_disposed || now < _dueTimestamp)
                        return;
                    _dueTimestamp = _periodTicks == 0
                        ? long.MaxValue
                        : checked(now + _periodTicks);
                }
                owner.RecordTimerFire();
                callback(state);
            }

            public void Dispose()
            {
                lock (_gate)
                {
                    if (_disposed)
                        return;
                    _disposed = true;
                    _dueTimestamp = long.MaxValue;
                }
                owner.Remove(this);
            }

            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }
}
