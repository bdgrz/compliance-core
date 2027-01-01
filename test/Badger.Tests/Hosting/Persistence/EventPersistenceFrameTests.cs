using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Badger;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Criteria.Events;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Commands;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Events;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Events;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Execution.Persistence;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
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
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Cntryl.Fitz;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Tests.Testing;
namespace Badger.Tests.Hosting.Persistence;

public sealed class EventPersistenceFrameTests
{
    static readonly DateTimeOffset Now = new(2026, 10, 22, 12, 0, 0, TimeSpan.Zero);
    static readonly EventStreamAddress Stream = new("ténant", "events", "récord");
    readonly Uuid _aggregate = Uuid.CreateVersion4();

    [Fact]
    public async Task ShouldRejectBeforeSessionGivenEnvelopeCannotRoundTripExactly()
    {
        // Arrange
        using var provider = Compose();
        var serializer = new NonCanonicalSerializer(provider.GetRequiredService<IDomainEventSerializer>());
        var streams = new RecordingStreamClient();
        var store = Guard(new FitzEventStore(streams, serializer), serializer);

        // Act
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await store.AppendAsync(Stream, 0, [Event("Acme", 1)], TestContext.Current.CancellationToken));

        // Assert
        Assert.Contains("canonical envelope", failure.Message, StringComparison.Ordinal);
        Assert.Equal(0, streams.Begins);
        Assert.Empty(streams.Bodies);
    }

    [Fact]
    public async Task ShouldPersistCheckedSnapshotGivenPayloadChangesWhileSessionOpens()
    {
        // Arrange
        using var provider = Compose();
        var serializer = provider.GetRequiredService<IDomainEventSerializer>();
        var ids = new List<Uuid> { Uuid.CreateVersion4() };
        var streams = new RecordingStreamClient
        {
            Beginning = () => ids.AddRange(Enumerable.Range(0, 2000).Select(_ => Uuid.CreateVersion4())),
        };
        var store = Guard(new FitzEventStore(streams, serializer), serializer);
        var ev = new ResponsibilityAssigned(Uuid.CreateVersion4(), Uuid.CreateVersion4(), Uuid.CreateVersion4(),
            ResponsibilityType.ControlOwner, new ResponsibilityScope("control", Uuid.CreateVersion4(),
                Uuid.CreateVersion4(), 1), Now, Uuid.CreateVersion4(), Now, null, ids, "Test");
        ev.AttachMetadata(Event("metadata", 1).Metadata);
        var checkedBytes = serializer.Serialize(ev).ToArray();

        // Act
        await store.AppendAsync(Stream, 0, [ev], TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(2001, ids.Count);
        Assert.Equal(checkedBytes, Assert.Single(streams.Bodies));
        Assert.Single(Assert.IsType<ResponsibilityAssigned>(serializer.Deserialize(streams.Bodies[0])).SeparationOfDutiesWaiverIds);
    }

    [Fact]
    public async Task ShouldRejectWholeBatchBeforeSessionGivenOversizedLaterEvent()
    {
        // Arrange
        using var provider = Compose();
        var serializer = provider.GetRequiredService<IDomainEventSerializer>();
        var streams = new RecordingStreamClient();
        var store = Guard(new FitzEventStore(streams, serializer), serializer);
        var first = Event("Acme", 1);
        var second = Event(new string('x', 70_000), 2);

        // Act
        var failure = await Record.ExceptionAsync(async () =>
            await store.AppendAsync(Stream, 0, [first, second], TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<EventFrameSizeException>(failure);
        Assert.Equal(0, streams.Begins);
        Assert.Empty(streams.Bodies);
        Assert.Equal(0, streams.Commits);
    }

    [Fact]
    public async Task ShouldIncludeAttributionInLimitGivenSmallBusinessPayload()
    {
        // Arrange
        using var provider = Compose();
        var serializer = provider.GetRequiredService<IDomainEventSerializer>();
        var streams = new RecordingStreamClient();
        var store = Guard(new FitzEventStore(streams, serializer), serializer);
        var ev = Event("Acme", 1, new string('a', 66_000));

        // Act
        var failure = await Record.ExceptionAsync(async () =>
            await store.AppendAsync(Stream, 0, [ev], TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<EventFrameSizeException>(failure);
        Assert.Equal(0, streams.Begins);
    }

    [Fact]
    public async Task ShouldRejectCriteriaEnvelopeBeforeAppendGivenOversizedAttribution()
    {
        // Arrange
        using var provider = Compose();
        var serializer = provider.GetRequiredService<IDomainEventSerializer>();
        var streams = new RecordingStreamClient();
        var store = Guard(new FitzEventStore(streams, serializer), serializer);
        var ev = new EditionLabelReservationFenced("2017_tsc", Uuid.CreateVersion4(), Uuid.CreateVersion4(),
            Uuid.CreateVersion4(), Uuid.CreateVersion4(), "cancelled");
        ev.AttachMetadata(Event("metadata", 1, new string('a', 20_000)).Metadata);

        // Act
        var failure = await Record.ExceptionAsync(async () => await store.AppendAsync(Stream, 0, [ev], TestContext.Current.CancellationToken));

        // Assert
        var size = Assert.IsType<EventFrameSizeException>(failure);
        Assert.Equal(FitzFrameLimits.SmallEventMaximumBytes, size.MaximumBytes);
        Assert.Equal(0, streams.Begins);
        Assert.Empty(streams.Bodies);
    }

    [Fact]
    public async Task ShouldRejectPlatformOperatorEnvelopeBeforeAppendGivenOversizedAttribution()
    {
        // Arrange
        using var provider = Compose();
        var serializer = provider.GetRequiredService<IDomainEventSerializer>();
        var streams = new RecordingStreamClient();
        var store = Guard(new FitzEventStore(streams, serializer), serializer);
        var actor = Uuid.CreateVersion4();
        var ev = new PlatformOperatorAccessGranted(Uuid.CreateVersion4(), Uuid.CreateVersion4(), 0,
            actor, new ActorAttribution(actor.ToString(), "bdgrz"), "approved");
        ev.AttachMetadata(Event("metadata", 1, new string('a', 20_000)).Metadata);

        // Act
        var failure = await Record.ExceptionAsync(async () => await store.AppendAsync(Stream, 0, [ev], TestContext.Current.CancellationToken));

        // Assert
        var size = Assert.IsType<EventFrameSizeException>(failure);
        Assert.Equal(FitzFrameLimits.SmallEventMaximumBytes, size.MaximumBytes);
        Assert.Equal(0, streams.Begins);
        Assert.Empty(streams.Bodies);
    }

    [Fact]
    public async Task ShouldRejectPrimaryOperatorEnvelopeBeforeAppendGivenOversizedAttribution()
    {
        // Arrange
        using var provider = Compose();
        var serializer = provider.GetRequiredService<IDomainEventSerializer>();
        var streams = new RecordingStreamClient();
        var store = Guard(new FitzEventStore(streams, serializer), serializer);
        var actor = Uuid.CreateVersion4();
        var ev = new PrimaryPlatformOperatorSeatReserved(Uuid.CreateVersion4(), 0, Uuid.CreateVersion4(),
            Uuid.CreateVersion4(), Uuid.CreateVersion4(), 1, false, Uuid.Empty,
            actor, new ActorAttribution(actor.ToString(), "bdgrz"));
        ev.AttachMetadata(Event("metadata", 1, new string('a', 20_000)).Metadata);

        // Act
        var failure = await Record.ExceptionAsync(async () => await store.AppendAsync(Stream, 0, [ev], TestContext.Current.CancellationToken));

        // Assert
        var size = Assert.IsType<EventFrameSizeException>(failure);
        Assert.Equal(FitzFrameLimits.SmallEventMaximumBytes, size.MaximumBytes);
        Assert.Equal(0, streams.Begins);
        Assert.Empty(streams.Bodies);
    }

    [Fact]
    public async Task ShouldRejectAccessPolicyEnvelopeBeforeAppendGivenOversizedAttribution()
    {
        // Arrange
        using var provider = Compose();
        var serializer = provider.GetRequiredService<IDomainEventSerializer>();
        var streams = new RecordingStreamClient();
        var store = Guard(new FitzEventStore(streams, serializer), serializer);
        var content = new ImmutableContentRef(Uuid.CreateVersion4(), new string('a', 64), 10,
            "application/json", "access-policy-v1");
        var ev = new AccessPolicyActivated(Uuid.CreateVersion4(), 0, 1, content,
            new ActorAttribution("portia:system", "Portia"));
        ev.AttachMetadata(Event("metadata", 1, new string('a', 20_000)).Metadata);

        // Act
        var failure = await Record.ExceptionAsync(async () => await store.AppendAsync(Stream, 0, [ev], TestContext.Current.CancellationToken));

        // Assert
        var size = Assert.IsType<EventFrameSizeException>(failure);
        Assert.Equal(FitzFrameLimits.SmallEventMaximumBytes, size.MaximumBytes);
        Assert.Equal(0, streams.Begins);
        Assert.Empty(streams.Bodies);
    }

    [Fact]
    public async Task ShouldPersistCriteriaEnvelopeGivenSmallAttributedFact()
    {
        // Arrange
        using var provider = Compose();
        var serializer = provider.GetRequiredService<IDomainEventSerializer>();
        var streams = new RecordingStreamClient();
        var store = Guard(new FitzEventStore(streams, serializer), serializer);
        var ev = new EditionLabelReservationFenced("2017_tsc", Uuid.CreateVersion4(), Uuid.CreateVersion4(),
            Uuid.CreateVersion4(), Uuid.CreateVersion4(), "cancelled");
        ev.AttachMetadata(Event("metadata", 1).Metadata);

        // Act
        await store.AppendAsync(Stream, 0, [ev], TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(1, streams.Begins);
        Assert.Single(streams.Bodies);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task ShouldEnforceExactAppendBoundaryGivenUnicodeRoute(int excess)
    {
        // Arrange
        using var provider = Compose();
        var serializer = provider.GetRequiredService<IDomainEventSerializer>();
        var streams = new RecordingStreamClient();
        var store = Guard(new FitzEventStore(streams, serializer), serializer);
        var overhead = serializer.Serialize(Event("", 1)).Length;
        var allowed = ushort.MaxValue - Encoding.UTF8.GetByteCount(Stream.ToString()) - 26;
        var ev = Event(new string('x', allowed - overhead + excess), 1);
        Assert.Equal(allowed + excess, serializer.Serialize(ev).Length);

        // Act
        var failure = await Record.ExceptionAsync(async () =>
            await store.AppendAsync(Stream, 7, [ev], TestContext.Current.CancellationToken));

        // Assert
        if (excess == 0)
        {
            Assert.Null(failure);
            Assert.Equal(1, streams.Begins);
            Assert.Equal(1, streams.Commits);
            Assert.Equal(7ul, Assert.Single(streams.Offsets));
            Assert.Equal(serializer.Serialize(ev).ToArray(), Assert.Single(streams.Bodies));
            Assert.Equal(Encoding.UTF8.GetBytes(Stream.ToString()), Assert.Single(streams.Metadata));
            var operation = PinnedFitzFrameTests.OperationPayload(true, streams.Metadata[0], [], streams.Bodies[0]);
            Assert.Equal(ushort.MaxValue + FitzLimits.MinFrameSize,
                PinnedFitzFrameTests.Encode("StreamAppend", operation).Length);
        }
        else
        {
            Assert.IsType<EventFrameSizeException>(failure);
            Assert.Equal(0, streams.Begins);
        }
    }

    [Fact]
    public async Task ShouldSerializeWholeBatchBeforeSessionGivenLaterSerializerFailure()
    {
        // Arrange
        using var provider = Compose();
        var serializer = new FailingSerializer(provider.GetRequiredService<IDomainEventSerializer>());
        var streams = new RecordingStreamClient();
        var store = Guard(new FitzEventStore(streams, serializer), serializer);

        // Act
        var failure = await Assert.ThrowsAsync<JsonException>(async () =>
            await store.AppendAsync(Stream, 0, [Event("Acme", 1), Event("fail", 2)], TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal("Serializer failure", failure.Message);
        Assert.Equal(0, streams.Begins);
        Assert.Empty(streams.Bodies);
    }

    [Fact]
    public async Task ShouldAvoidSessionGivenEmptyOrCanceledBatch()
    {
        // Arrange
        using var provider = Compose();
        var serializer = provider.GetRequiredService<IDomainEventSerializer>();
        var streams = new RecordingStreamClient();
        var store = Guard(new FitzEventStore(streams, serializer), serializer);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        // Act
        await store.AppendAsync(Stream, 0, [], TestContext.Current.CancellationToken);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await store.AppendAsync(Stream, 0, [Event("Acme", 1)], canceled.Token));

        // Assert
        Assert.Equal(0, streams.Begins);
    }

    [Fact]
    public async Task ShouldForwardReadsAndNotificationsGivenDecoratedEventStore()
    {
        // Arrange
        using var provider = Compose();
        var serializer = provider.GetRequiredService<IDomainEventSerializer>();
        var inner = new ObservableStore();
        var store = Guard(inner, serializer);
        var pattern = EventStreamPattern.ForPattern("ténant", "events");
        using var cancellation = new CancellationTokenSource();

        // Act
        await foreach (var _ in store.ReadAsync(Stream, 9, cancellation.Token))
        {
        }
        await foreach (var _ in store.ReadAsync(pattern, new EventCursor("cursor"), cancellation.Token))
        {
        }
        var subscription = await ((IDomainEventNotifier)store).SubscribeAsync(pattern, cancellation.Token);
        await subscription.WaitAsync(cancellation.Token);
        await subscription.DisposeAsync();

        // Assert
        Assert.Equal(Stream, inner.ReadStream);
        Assert.Equal(9ul, inner.ReadOffset);
        Assert.Equal(pattern, inner.ReadPattern);
        Assert.Equal(new EventCursor("cursor"), inner.ReadCursor);
        Assert.Equal(pattern, inner.SubscriptionPattern);
        Assert.Equal(cancellation.Token, inner.Token);
        Assert.True(inner.Subscription.Waited);
        Assert.True(inner.Subscription.Disposed);
    }

    TenantRegistered Event(string name, ulong revision, string subject = "subject")
    {
        var ev = new TenantRegistered(_aggregate, Uuid.CreateVersion4(), name, "acme");
        ev.AttachMetadata(new DomainEventMetadata(Uuid.CreateVersion4(), _aggregate, revision,
            Now, Uuid.CreateVersion4(), Uuid.CreateVersion4())
        {
            ExecutionId = Uuid.CreateVersion4(),
            Actor = new ActorAttribution(subject, "issuer"),
        });
        return ev;
    }

    internal static ServiceProvider Compose() => PersistenceTestServices.Compose();

    static PersistenceEventStore Guard(IEventStore inner, IDomainEventSerializer serializer) =>
        new(inner, serializer);

    sealed class FailingSerializer(IDomainEventSerializer inner) : IDomainEventSerializer
    {
        public ReadOnlyMemory<byte> Serialize(DomainEvent ev) => ev is TenantRegistered { Name: "fail" }
            ? throw new JsonException("Serializer failure") : inner.Serialize(ev);
        public DomainEvent Deserialize(ReadOnlyMemory<byte> data) => inner.Deserialize(data);
    }

    sealed class NonCanonicalSerializer(IDomainEventSerializer inner) : IDomainEventSerializer
    {
        public ReadOnlyMemory<byte> Serialize(DomainEvent ev) => inner.Serialize(ev);
        public DomainEvent Deserialize(ReadOnlyMemory<byte> data)
        {
            var ev = (TenantRegistered)inner.Deserialize(data);
            var changed = ev with { Name = "Changed while snapshotting" };
            changed.AttachMetadata(ev.Metadata);
            return changed;
        }
    }

    sealed class RecordingStreamClient : IStreamClient, IStreamSession
    {
        public int Begins { get; private set; }
        public int Commits { get; private set; }
        public List<byte[]> Bodies { get; } = [];
        public List<byte[]> Metadata { get; } = [];
        public List<ulong> Offsets { get; } = [];
        public Action? Beginning { get; init; }

        public Task<IStreamSession> BeginAsync(string route, ReadOnlyMemory<byte>? ingestMetadata = null,
            CancellationToken ct = default)
        {
            Beginning?.Invoke();
            Begins++;
            return Task.FromResult<IStreamSession>(this);
        }

        public Task<ulong?> AppendAsync(ulong expectedOffset, ReadOnlyMemory<byte> body,
            ReadOnlyMemory<byte>? metadata = null, string? discriminator = null, CancellationToken ct = default)
        {
            Bodies.Add(body.ToArray());
            Metadata.Add(metadata?.ToArray() ?? []);
            Offsets.Add(expectedOffset);
            return Task.FromResult<ulong?>(expectedOffset);
        }

        public Task CommitAsync(StreamCommitMode mode, CancellationToken ct = default)
        {
            Assert.Equal(StreamCommitMode.Sync, mode);
            Commits++;
            return Task.CompletedTask;
        }

        public Task RollbackAsync(CancellationToken ct = default) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        public IAsyncEnumerable<StreamReadBatch> ReadAsync(string route, ulong fromOffset, StreamReadMode mode,
            StreamReadOptions? options = null, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<StreamRecord?> PeekAsync(string route, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<StreamMetadata> MetadataAsync(string route, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<StreamSubscription> SubscribeAsync(string pattern, CancellationToken ct = default) => throw new NotSupportedException();
    }

    sealed class ObservableStore : IEventStore, IDomainEventNotifier
    {
        public EventStreamAddress? ReadStream { get; private set; }
        public ulong ReadOffset { get; private set; }
        public EventStreamPattern? ReadPattern { get; private set; }
        public EventCursor? ReadCursor { get; private set; }
        public EventStreamPattern? SubscriptionPattern { get; private set; }
        public CancellationToken Token { get; private set; }
        public ObservableSubscription Subscription { get; } = new();
        public ValueTask AppendAsync(EventStreamAddress stream, ulong expectedStreamPosition,
            IReadOnlyList<DomainEvent> events, CancellationToken ct = default) => throw new NotSupportedException();
        public async IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamAddress stream, ulong fromOffset,
            [EnumeratorCancellation] CancellationToken ct)
        {
            ReadStream = stream;
            ReadOffset = fromOffset;
            Token = ct;
            await Task.CompletedTask;
            yield break;
        }
        public async IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamPattern pattern, EventCursor cursor,
            [EnumeratorCancellation] CancellationToken ct)
        {
            ReadPattern = pattern;
            ReadCursor = cursor;
            Token = ct;
            await Task.CompletedTask;
            yield break;
        }
        public ValueTask<IDomainEventSubscription> SubscribeAsync(EventStreamPattern pattern, CancellationToken ct = default)
        {
            SubscriptionPattern = pattern;
            Token = ct;
            return ValueTask.FromResult<IDomainEventSubscription>(Subscription);
        }
    }

    sealed class ObservableSubscription : IDomainEventSubscription
    {
        public bool Waited { get; private set; }
        public bool Disposed { get; private set; }
        public ValueTask WaitAsync(CancellationToken ct = default)
        {
            Waited = true;
            return ValueTask.CompletedTask;
        }
        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }
}
