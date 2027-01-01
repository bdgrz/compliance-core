using Badger.Execution.Persistence;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Evaluations.Tests;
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
using Badger.Features.AccessControl.Handlers;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Tests.Testing;
namespace Badger.Tests.Features.Processes.Tests;

public sealed class FitzKvProcessRecordStoreTests
{
    static readonly DateTimeOffset Now = new(2026, 10, 23, 12, 0, 0, TimeSpan.Zero);

    static ProcessRecord Fresh() => ProcessRecord.Start(ProcessTestHost.Key, ProcessTestHost.Source, "initial",
        ProcessTestHost.Intent, ["t1"], Now);

    [Fact]
    public async Task ShouldRoundTripGivenProcessRecordExceedsSingleFrame()
    {
        // Arrange
        var (store, _) = Create();
        var targets = Enumerable.Range(0, 2000).Select(index => $"target-{index:D4}-{new string('x', 64)}").ToArray();
        var fresh = ProcessRecord.Start(ProcessTestHost.Key, ProcessTestHost.Source, "initial",
            ProcessTestHost.Intent, targets, Now);

        // Act
        var stored = await store.CreateIfAbsentAsync(fresh, TestContext.Current.CancellationToken);
        var read = await store.ReadAsync(fresh.Key, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(stored, read);
        Assert.Equal(2000, read!.Targets.Count);
    }

    [Fact]
    public async Task ShouldFailClosedGivenCorruptedProcessPayloadChunk()
    {
        // Arrange
        var (store, kv) = Create();
        var stored = await store.CreateIfAbsentAsync(Fresh(), TestContext.Current.CancellationToken);
        var route = FitzKvProcessRecordStore.Route(stored.Key);
        var chunk = kv.Snapshot(route).First(pair => System.Text.Encoding.UTF8.GetString(pair.Key.Span)
            .Contains("/chunk/", StringComparison.Ordinal));
        var bytes = chunk.Value.ToArray();
        bytes[0] ^= 0xFF;
        kv.Seed(route, chunk.Key, bytes);

        // Act
        var failure = await Record.ExceptionAsync(() => store.ReadAsync(stored.Key, TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<InvalidOperationException>(failure);
    }

    [Fact]
    public async Task ShouldReturnExistingRecordGivenSecondCreate()
    {
        // Arrange
        var (store, _) = Create();
        var first = await store.CreateIfAbsentAsync(Fresh(), TestContext.Current.CancellationToken);
        var advanced = await store.ReplaceAsync(first with { StageIndex = 1 }, first.Version, TestContext.Current.CancellationToken);

        // Act
        var second = await store.CreateIfAbsentAsync(Fresh(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(advanced, second);
        Assert.Equal(2, second.Version);
    }

    [Fact]
    public async Task ShouldRejectReplaceGivenStaleVersion()
    {
        // Arrange
        var (store, _) = Create();
        var first = await store.CreateIfAbsentAsync(Fresh(), TestContext.Current.CancellationToken);
        await store.ReplaceAsync(first with { StageIndex = 1 }, first.Version, TestContext.Current.CancellationToken);

        // Act
        var failure = await Record.ExceptionAsync(() => store.ReplaceAsync(first with { StageIndex = 2 }, first.Version, TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<ProcessConcurrencyException>(failure);
        Assert.Equal(1, (await store.ReadAsync(ProcessTestHost.Key, TestContext.Current.CancellationToken))!.StageIndex);
    }

    [Fact]
    public async Task ShouldIndexByDueTimeAndDropTerminalRecordsGivenScan()
    {
        // Arrange
        var (store, _) = Create();
        var record = await store.CreateIfAbsentAsync(Fresh(), TestContext.Current.CancellationToken);
        var later = await store.CreateIfAbsentAsync(Fresh() with
        {
            Key = ProcessTestHost.Key with { RootOperationId = Uuid.CreateVersion4() },
            NextDueAt = Now.AddMinutes(10),
        }, TestContext.Current.CancellationToken);

        // Act
        var dueNow = await store.ScanPendingAsync(ProcessTestHost.Process, Now, 10, TestContext.Current.CancellationToken);
        var dueLater = await store.ScanPendingAsync(ProcessTestHost.Process, Now.AddMinutes(10), 10, TestContext.Current.CancellationToken);
        await store.ReplaceAsync(record with { State = ProcessState.Completed }, record.Version, TestContext.Current.CancellationToken);
        var afterCompletion = await store.ScanPendingAsync(ProcessTestHost.Process, Now.AddMinutes(10), 10, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([ProcessTestHost.Key], dueNow);
        Assert.Equal(2, dueLater.Count);
        Assert.Equal([later.Key], afterCompletion);
    }

    [Fact]
    public async Task ShouldReachOtherShardGivenEarlierShardRemainsDue()
    {
        // Arrange
        var (store, _) = Create();
        var first = await store.CreateIfAbsentAsync(Fresh(), TestContext.Current.CancellationToken);
        var second = await store.CreateIfAbsentAsync(Fresh() with
        {
            Key = ProcessTestHost.Key with
            {
                RootOperationId = Uuid.Parse("01000000-0000-4000-8000-0000000000d1",
                    System.Globalization.CultureInfo.InvariantCulture),
            },
        }, TestContext.Current.CancellationToken);

        // Act
        var firstScan = await store.ScanPendingAsync(ProcessTestHost.Process, Now, 1, TestContext.Current.CancellationToken);
        var nextScan = await store.ScanPendingAsync(ProcessTestHost.Process, Now, 1, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([first.Key], firstScan);
        Assert.Equal([second.Key], nextScan);
    }

    [Fact]
    public async Task ShouldRetryFromBeginGivenIsolationConflict()
    {
        // Arrange
        var (store, kv) = Create();
        kv.FailNext(KvTestOperation.Begin, nameof(FitzErrorCodes.KvIsolationConflict), "lost lock", null);

        // Act
        var record = await store.CreateIfAbsentAsync(Fresh(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(1, record.Version);
        Assert.Equal(record, await store.ReadAsync(ProcessTestHost.Key, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldReturnNullGivenUnknownKey()
    {
        // Arrange
        var (store, _) = Create();

        // Act
        var record = await store.ReadAsync(ProcessTestHost.Key, TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(record);
    }

    static (FitzKvProcessRecordStore Store, InMemoryKvClient Kv) Create()
    {
        var kv = new InMemoryKvClient();
        return (new FitzKvProcessRecordStore(new PersistenceKvClient(kv)), kv);
    }
}
