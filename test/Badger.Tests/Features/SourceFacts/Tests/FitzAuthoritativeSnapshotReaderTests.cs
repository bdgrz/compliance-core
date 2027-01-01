using Badger.Tests.Hosting.Persistence;
using Cntryl.Fitz;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Projections;
using Badger.Features.SourceFacts.Services;
using Badger.Features.Tenants.Processes;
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
using Badger.Tests.Features.Work.Tests;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Events;
namespace Badger.Tests.Features.SourceFacts.Tests;

public sealed class FitzAuthoritativeSnapshotReaderTests
{
    const string Realm = "tenant-a";
    static readonly DateTimeOffset Now = new(2026, 10, 23, 12, 0, 0, TimeSpan.Zero);
    static readonly SnapshotSelector Tenants = new("tenants");
    static readonly SnapshotSelector Other = new("tenants", "acme");

    [Fact]
    public void ShouldUseCanonicalRouteGivenGlobalResourceSelector()
    {
        // Arrange
        var selector = new SnapshotSelector("tenants", "acme");

        // Act
        var route = selector.Route;

        // Assert
        Assert.Equal("stream://*/tenants/acme", route);
    }

    [Fact]
    public async Task ShouldExcludePublicationGivenAppendAfterCut()
    {
        // Arrange
        var (reader, streams, serializer) = Create();
        Append(streams, serializer, Realm, "acme", 0);
        Append(streams, serializer, Realm, "beta", 0);
        var capture = await reader.CaptureAsync(TestContext.Current.CancellationToken);
        Append(streams, serializer, Realm, "late", 0);

        // Act
        var result = await reader.ReadAtAsync(Tenants, Realm, capture.Cut, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(2UL, capture.Cut.GlobalWatermarkExclusive);
        Assert.Equal([0UL, 1UL], result.Facts.Select(fact => fact.Locator.GlobalPosition));
        Assert.DoesNotContain(result.Facts, fact => fact.Locator.Source.Resource == "late");
        Assert.True(result.IsComplete);
        Assert.Equal(2UL, result.Cursor.NextGlobalOffset);
    }

    [Fact]
    public async Task ShouldRejectGivenCursorFromAnotherSelector()
    {
        // Arrange
        var (reader, streams, serializer) = Create();
        Append(streams, serializer, Realm, "acme", 0);
        var capture = await reader.CaptureAsync(TestContext.Current.CancellationToken);
        var first = await reader.ReadAtAsync(Tenants, Realm, capture.Cut, ct: TestContext.Current.CancellationToken);
        var before = streams.Requests.Count;

        // Act
        var failure = await Record.ExceptionAsync(() => reader.ReadAtAsync(Other, Realm, capture.Cut, first.Cursor, TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<SourceFactVerificationException>(failure);
        Assert.Equal(before, streams.Requests.Count);
    }

    [Fact]
    public async Task ShouldRejectCursorGivenAnotherTenantScope()
    {
        // Arrange
        var (reader, streams, serializer) = Create();
        Append(streams, serializer, Realm, "acme", 0);
        Append(streams, serializer, "tenant-b", "acme", 0);
        var capture = await reader.CaptureAsync(TestContext.Current.CancellationToken);
        var first = await reader.ReadAtAsync(Tenants, Realm, capture.Cut, ct: TestContext.Current.CancellationToken);

        // Act
        var failure = await Record.ExceptionAsync(() => reader.ReadAtAsync(Tenants, "tenant-b", capture.Cut,
            first.Cursor, TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<SourceFactVerificationException>(failure);
    }

    [Fact]
    public async Task ShouldRejectCursorGivenAnotherCapturedCut()
    {
        // Arrange
        var (reader, streams, serializer) = Create();
        Append(streams, serializer, Realm, "acme", 0);
        var earlier = await reader.CaptureAsync(TestContext.Current.CancellationToken);
        Append(streams, serializer, Realm, "acme", 1);
        var later = await reader.CaptureAsync(TestContext.Current.CancellationToken);
        var first = await reader.ReadAtAsync(Tenants, Realm, later.Cut, ct: TestContext.Current.CancellationToken);

        // Act
        var failure = await Record.ExceptionAsync(() => reader.ReadAtAsync(Tenants, Realm, earlier.Cut,
            first.Cursor, TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<SourceFactVerificationException>(failure);
    }

    [Fact]
    public async Task ShouldReadCompleteOwnScopeGivenUnrelatedRealmHistoryWasRetainedAway()
    {
        // Arrange
        var (reader, streams, serializer) = Create();
        streams.Append(new EventStreamAddress("tenant-b", "tenants", "acme"), Array.Empty<byte>(), skipResource: 3);
        Append(streams, serializer, Realm, "acme", 0);
        var capture = await reader.CaptureAsync(TestContext.Current.CancellationToken);

        // Act
        var result = await reader.ReadAtAsync(Tenants, Realm, capture.Cut, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsComplete);
        Assert.Equal(Realm, Assert.Single(result.Facts).Locator.Source.Realm);
        Assert.Equal(1, serializer.Deserializations);
    }

    [Fact]
    public async Task ShouldReadCompleteOwnScopeGivenFilteredRecordBelongsToAnotherRealm()
    {
        // Arrange
        var (reader, streams, serializer) = Create();
        streams.Append(new EventStreamAddress("tenant-b", "tenants", "acme"), Array.Empty<byte>(), filtered: true);
        Append(streams, serializer, Realm, "acme", 0);
        var capture = await reader.CaptureAsync(TestContext.Current.CancellationToken);

        // Act
        var result = await reader.ReadAtAsync(Tenants, Realm, capture.Cut, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsComplete);
        Assert.Equal(Realm, Assert.Single(result.Facts).Locator.Source.Realm);
        Assert.Equal(1, serializer.Deserializations);
    }

    [Fact]
    public async Task ShouldUseFreshSnapshotPerSelectorGivenTwoSelectors()
    {
        // Arrange
        var (reader, streams, serializer) = Create(pageSize: 1);
        Append(streams, serializer, Realm, "acme", 0);
        Append(streams, serializer, Realm, "acme", 1);
        var capture = await reader.CaptureAsync(TestContext.Current.CancellationToken);

        // Act
        await reader.ReadAtAsync(Tenants, Realm, capture.Cut, ct: TestContext.Current.CancellationToken);
        await reader.ReadAtAsync(Other, Realm, capture.Cut, ct: TestContext.Current.CancellationToken);

        // Assert
        var anchor = streams.Requests[0];
        var firstOfEach = streams.Requests.Skip(1).ToList();
        Assert.Equal("stream://**", anchor.Route);
        Assert.Equal(2, firstOfEach.Count);
        Assert.Equal(StreamReadMode.Replay, anchor.Mode);
        Assert.All(streams.Requests, request => Assert.Equal(StreamReadMode.Replay, request.Mode));
        Assert.All(streams.Requests.Skip(1), request => Assert.StartsWith("stream://*/", request.Route, StringComparison.Ordinal));
        Assert.All(firstOfEach, request => Assert.Equal(1UL, request.BatchSize));
    }

    [Fact]
    public async Task ShouldReadNothingGivenEmptyCutThenFirstAppend()
    {
        // Arrange
        var (reader, streams, serializer) = Create();
        var capture = await reader.CaptureAsync(TestContext.Current.CancellationToken);
        Append(streams, serializer, Realm, "acme", 0);

        // Act
        var result = await reader.ReadAtAsync(Tenants, Realm, capture.Cut, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(0UL, capture.Cut.GlobalWatermarkExclusive);
        Assert.Empty(result.Facts);
        Assert.True(result.IsComplete);
        Assert.Equal(0UL, result.Cursor.NextGlobalOffset);
        Assert.Single(streams.Requests);
    }

    [Fact]
    public async Task ShouldContinuePastPageSizeGivenManyRecords()
    {
        // Arrange
        var (reader, streams, serializer) = Create(pageSize: 2);
        for (ulong i = 0; i < 5; i++)
            Append(streams, serializer, Realm, "acme", i);
        var capture = await reader.CaptureAsync(TestContext.Current.CancellationToken);
        Append(streams, serializer, Realm, "acme", 5);

        // Act
        var result = await reader.ReadAtAsync(Other, Realm, capture.Cut, ct: TestContext.Current.CancellationToken);

        // Assert
        var selectorReads = streams.Requests.Skip(1).ToList();
        Assert.Equal([0UL, 1UL, 2UL, 3UL, 4UL], result.Facts.Select(fact => fact.Locator.ResourcePosition));
        Assert.Single(selectorReads);
        Assert.Equal(0UL, selectorReads[0].Start);
        Assert.Equal(1UL, selectorReads[0].BatchSize);
        Assert.True(streams.BatchesProduced > 3);
        Assert.Equal(5UL, result.Cursor.NextGlobalOffset);
    }

    [Fact]
    public async Task ShouldResumeGivenPersistedCursor()
    {
        // Arrange
        var (reader, streams, serializer) = Create(pageSize: 2);
        for (ulong i = 0; i < 4; i++)
            Append(streams, serializer, Realm, "acme", i);
        var capture = await reader.CaptureAsync(TestContext.Current.CancellationToken);
        var full = await reader.ReadAtAsync(Other, Realm, capture.Cut, ct: TestContext.Current.CancellationToken);
        var resume = full.Cursor with { NextGlobalOffset = 2 };

        // Act
        var result = await reader.ReadAtAsync(Other, Realm, capture.Cut, resume, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([2UL, 3UL], result.Facts.Select(fact => fact.Locator.GlobalPosition));
    }

    [Fact]
    public async Task ShouldNotDeserializeGivenRecordFromAnotherRealm()
    {
        // Arrange
        var (reader, streams, serializer) = Create();
        Append(streams, serializer, "tenant-b", "acme", 0);
        Append(streams, serializer, Realm, "acme", 0);
        Append(streams, serializer, "tenant-b", "beta", 0);
        var capture = await reader.CaptureAsync(TestContext.Current.CancellationToken);

        // Act
        var result = await reader.ReadAtAsync(Tenants, Realm, capture.Cut, ct: TestContext.Current.CancellationToken);

        // Assert
        var fact = Assert.Single(result.Facts);
        Assert.Equal(Realm, fact.Locator.Source.Realm);
        Assert.Equal(1UL, fact.Locator.GlobalPosition);
        Assert.Equal(0UL, fact.Locator.RealmPosition);
        Assert.Equal(1, serializer.Deserializations);
    }

    [Fact]
    public async Task ShouldFailClosedGivenFilteredRecord()
    {
        // Arrange
        var (reader, streams, serializer) = Create();
        Append(streams, serializer, Realm, "acme", 0);
        streams.Append(new EventStreamAddress(Realm, "tenants", "acme"), Array.Empty<byte>(), filtered: true);
        var capture = await reader.CaptureAsync(TestContext.Current.CancellationToken);

        // Act
        var failure = await Record.ExceptionAsync(() => reader.ReadAtAsync(Tenants, Realm, capture.Cut, ct: TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<SourceFactVerificationException>(failure);
    }

    [Fact]
    public async Task ShouldFailClosedGivenRetainedAwayRecord()
    {
        // Arrange
        var (reader, streams, serializer) = Create();
        streams.Append(new EventStreamAddress(Realm, "tenants", "acme"), Body(serializer, Realm, "acme", 3), skipResource: 3);
        var capture = await reader.CaptureAsync(TestContext.Current.CancellationToken);

        // Act
        var failure = await Record.ExceptionAsync(() => reader.ReadAtAsync(Tenants, Realm, capture.Cut, ct: TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<SourceFactVerificationException>(failure);
    }

    static (FitzAuthoritativeSnapshotReader Reader, ScriptedStreamClient Streams, CountingSerializer Serializer)
        Create(int pageSize = 100)
    {
        var provider = EventPersistenceFrameTests.Compose();
        var serializer = new CountingSerializer(provider.GetRequiredService<IDomainEventSerializer>());
        var streams = new ScriptedStreamClient { PageSize = pageSize };
        return (new FitzAuthoritativeSnapshotReader(streams, serializer), streams, serializer);
    }

    static void Append(ScriptedStreamClient streams, IDomainEventSerializer serializer, string realm, string resource,
        ulong version) =>
        streams.Append(new EventStreamAddress(realm, "tenants", resource), Body(serializer, realm, resource, version));

    static byte[] Body(IDomainEventSerializer serializer, string realm, string resource, ulong version)
    {
        var aggregate = Uuid.CreateVersion4();
        var ev = new TenantRegistered(aggregate, Uuid.CreateVersion4(), resource, realm);
        ev.AttachMetadata(new DomainEventMetadata(Uuid.CreateVersion4(), aggregate, version + 1, Now));
        return serializer.Serialize(ev).ToArray();
    }
}
