using Badger.Tests.E2E;
using Cntryl.Fitz;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Tests.Testing;
namespace Badger.Tests.Features.Processes.Tests;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class FitzKvProcessRecordStoreBrokerTests(BrokerStackFixture broker) : IClassFixture<BrokerStackFixture>
{
    [Fact]
    public async Task ShouldPersistAndScanLargeProcessGivenRealBroker()
    {
        // Arrange
        await using var fitz = new FitzClient(new ClientConfig(new Uri(broker.WebSocketEndpoint, UriKind.Absolute)) { Timeout = TimeSpan.FromSeconds(10) });
        await fitz.ConnectWhenReadyAsync(new ConnectWhenReadyOptions(TimeSpan.FromSeconds(15)), TestContext.Current.CancellationToken);
        var store = new FitzKvProcessRecordStore(fitz.Kv);
        var now = DateTimeOffset.UtcNow;
        var key = ProcessTestHost.Key with { ProcessKind = $"BrokerProbe{Guid.NewGuid():N}" };
        var targets = Enumerable.Range(0, 2000).Select(index => $"target-{index:D4}-{new string('x', 64)}").ToArray();
        var pending = await store.CreateIfAbsentAsync(ProcessRecord.Start(key, ProcessTestHost.Source, "initial",
            ProcessTestHost.Intent, targets, now), TestContext.Current.CancellationToken);

        // Act
        var read = await store.ReadAsync(key, TestContext.Current.CancellationToken);
        var due = await store.ScanPendingAsync(key.ProcessKind, now, 100, TestContext.Current.CancellationToken);
        await store.ReplaceAsync(pending with { State = ProcessState.Completed }, pending.Version, TestContext.Current.CancellationToken);
        var after = await store.ScanPendingAsync(key.ProcessKind, now, 100, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(pending, read);
        Assert.Equal([key], due);
        Assert.Empty(after);
    }
}
