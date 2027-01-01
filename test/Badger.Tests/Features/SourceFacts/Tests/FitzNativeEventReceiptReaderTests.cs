using Badger.Tests.Hosting.Persistence;
using Cntryl.Fitz;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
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
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Exports.Commands;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Events;
namespace Badger.Tests.Features.SourceFacts.Tests;

public sealed class FitzNativeEventReceiptReaderTests
{
    static readonly EventStreamAddress Stream = new("receipt-tenant", "tenants", "acme");
    static readonly DateTimeOffset Receipt = new(2026, 10, 24, 12, 0, 0, TimeSpan.Zero);
    [Fact]
    public async Task ShouldReturnVerifiedBrokerMillisecondsGivenOccurrenceTimePrecedesCommit()
    {
        // Arrange
        await using var provider = EventPersistenceFrameTests.Compose();
        var serializer = provider.GetRequiredService<IDomainEventSerializer>();
        var value = Source();
        var raw = Raw(serializer.Serialize(value));
        var client = new ResolverStreamClient((_, _) => [Page(raw)]);
        var reader = new FitzNativeEventReceiptReader(client, serializer);

        // Act
        var actual = await reader.RecordedAtAsync(new(Stream, value, 1, EventCursor.Start), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(Receipt, actual);
        Assert.NotEqual(value.Metadata.OccurredOn, actual);
        var request = Assert.Single(client.Requests);
        Assert.Equal(Stream.ToString(), request.Route);
        Assert.Equal(1UL, request.Start);
    }
    [Theory]
    [InlineData("route")]
    [InlineData("offset")]
    [InlineData("event_id")]
    [InlineData("aggregate_version")]
    [InlineData("aggregate_id")]
    [InlineData("occurrence_metadata")]
    [InlineData("payload")]
    [InlineData("timestamp_absent")]
    [InlineData("timestamp_overflow")]
    public async Task ShouldRefuseReceiptGivenExactNativeTupleOrPayloadDiffers(string changed)
    {
        // Arrange
        await using var provider = EventPersistenceFrameTests.Compose();
        var serializer = provider.GetRequiredService<IDomainEventSerializer>();
        var value = Source();
        var actual = value with { Name = changed == "payload" ? "Different owner payload" : value.Name };
        actual.AttachMetadata(value.Metadata with
        {
            EventId = changed == "event_id" ? Uuid.CreateVersion4() : value.Metadata.EventId,
            AggregateVersion = changed == "aggregate_version" ? 3UL : value.Metadata.AggregateVersion,
            AggregateId = changed == "aggregate_id" ? Uuid.CreateVersion4() : value.Metadata.AggregateId,
            OccurredOn = changed == "occurrence_metadata" ? value.Metadata.OccurredOn.AddSeconds(1) : value.Metadata.OccurredOn,
        });
        var raw = Raw(serializer.Serialize(actual)) with
        {
            Route = changed == "route" ? "stream://foreign-tenant/tenants/acme" : Stream.ToString(),
            Offset = changed == "offset" ? 2UL : 1UL,
            Timestamp = changed == "timestamp_absent" ? 0UL : changed == "timestamp_overflow" ? ulong.MaxValue : checked((ulong)Receipt.ToUnixTimeMilliseconds()),
        };
        var reader = new FitzNativeEventReceiptReader(new ResolverStreamClient((_, _) => [Page(raw)]), serializer);

        // Act
        var failure = await Record.ExceptionAsync(async () => await reader.RecordedAtAsync(new(Stream, value, 1, EventCursor.Start), TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<ImmutableContentIntegrityException>(failure);
    }
    [Fact]
    public async Task ShouldRemainPendingGivenExactBrokerReceiptIsAbsent()
    {
        // Arrange
        await using var provider = EventPersistenceFrameTests.Compose();
        var client = new ResolverStreamClient((_, start) => [new StreamReadBatch([], start, start, true)]);
        var reader = new FitzNativeEventReceiptReader(client, provider.GetRequiredService<IDomainEventSerializer>());

        // Act
        var failure = await Record.ExceptionAsync(async () => await reader.RecordedAtAsync(new(Stream, Source(), 1, EventCursor.Start), TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<ImmutableContentUnavailableException>(failure);
    }
    static TenantRegistered Source()
    {
        var value = new TenantRegistered(Uuid.CreateVersion4(), Uuid.CreateVersion4(), "Acme", "acme");
        value.AttachMetadata(new(Uuid.CreateVersion4(), Uuid.CreateVersion4(), 2, Receipt.AddDays(-10)));
        return value;
    }
    static StreamRecord Raw(ReadOnlyMemory<byte> bytes) => new(Stream.ToString(), 1, null, null, null, bytes, null, checked((ulong)Receipt.ToUnixTimeMilliseconds()));
    static StreamReadBatch Page(StreamRecord value) =>
        new([new StreamReadItem(value.Route, StreamReadItemKind.Event, value)], value.Offset,
            checked(value.Offset + 1), true);
}
