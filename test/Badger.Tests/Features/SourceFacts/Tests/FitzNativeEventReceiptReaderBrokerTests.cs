using Badger.Tests.E2E;
using Cntryl.Fitz;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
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
using Badger.Tests.Features.Exports.Tests;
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
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Events;
namespace Badger.Tests.Features.SourceFacts.Tests;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class FitzNativeEventReceiptReaderBrokerTests(BrokerStackFixture broker) : IClassFixture<BrokerStackFixture>
{
    [Fact]
    public async Task ShouldExposeActualBrokerCommitMillisecondsGivenOldOccurrenceAndPreparationCut()
    {
        // Arrange
        await using var factory = E2EAppFactory.Create(broker);
        using var http = factory.CreateClient();
        var stream = new EventStreamAddress("receipt-" + Guid.NewGuid().ToString("N"), "tenants", "acme");
        var events = factory.Services.GetRequiredService<IEventStore>();
        var serializer = factory.Services.GetRequiredService<IDomainEventSerializer>();
        var before = DateTimeOffset.UtcNow;
        var cutoff = before.AddMinutes(-1);
        var value = new TenantRegistered(Uuid.CreateVersion4(), Uuid.CreateVersion4(), "Acme", "acme");
        value.AttachMetadata(new(Uuid.CreateVersion4(), Uuid.CreateVersion4(), 1, cutoff.AddDays(-1)));
        await events.AppendAsync(stream, 0, [value], TestContext.Current.CancellationToken);
        var after = DateTimeOffset.UtcNow;
        var records = new List<DomainEventRecord>();
        await foreach (var record in events.ReadAsync(stream, 0, CancellationToken.None))
            records.Add(record);
        var source = Assert.Single(records);
        await using var fitz = new FitzClient(new ClientConfig(new Uri(broker.WebSocketEndpoint, UriKind.Absolute)) { Timeout = TimeSpan.FromSeconds(10) });
        await fitz.ConnectWhenReadyAsync(new ConnectWhenReadyOptions(TimeSpan.FromSeconds(15)), TestContext.Current.CancellationToken);
        var reader = new FitzNativeEventReceiptReader(fitz.Stream, serializer);

        // Act
        var recordedAt = await reader.RecordedAtAsync(source, TestContext.Current.CancellationToken);
        StreamReadBatch? raw = null;
        await foreach (var batch in fitz.Stream.ReadAsync(stream.ToString(), 0, StreamReadMode.Replay,
                           new StreamReadOptions { BatchSize = 1 }, TestContext.Current.CancellationToken))
        {
            raw = batch;
            break;
        }

        // Assert
        var committed = Assert.Single(raw!.Records);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(checked((long)committed.Timestamp)), recordedAt);
        Assert.True(recordedAt > cutoff);
        Assert.Equal(value.Metadata.OccurredOn, source.Event.Metadata.OccurredOn);
        Assert.InRange(recordedAt, before.AddSeconds(-5), after.AddSeconds(5));
        Assert.Equal(0, recordedAt.Ticks % TimeSpan.TicksPerMillisecond);
        Assert.Equal(source.Stream.ToString(), committed.Route);
        Assert.Equal(source.ResourceOffset, committed.Offset);
    }
}
