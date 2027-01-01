using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.NamedRecords.Processes;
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
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Tests.Testing;
namespace Badger.Tests.Features.Processes.Tests;

public sealed class ProcessSweepTests
{
    [Fact]
    public async Task ShouldResumeOverdueRecordsGivenSweep()
    {
        // Arrange
        await using var host = new ProcessTestHost();
        await host.StartAsync("t1");
        var sweep = host.Provider.GetRequiredService<ProcessSweep>();

        // Act
        var resumed = await sweep.SweepOnceAsync(CancellationToken.None);

        // Assert
        Assert.Equal(1, resumed);
        Assert.Equal(ProcessState.Completed, (await host.Store.ReadAsync(ProcessTestHost.Key, TestContext.Current.CancellationToken))!.State);
    }

    [Fact]
    public async Task ShouldResumeHealthyProcessGivenEarlierDueRecordCannotBeRead()
    {
        // Arrange
        await using var host = new ProcessTestHost(inner => new UnreadableFirstStore(inner));
        await host.StartAsync("t1");
        var source = ProcessTestHost.Source with { EventId = Uuid.CreateVersion4() };
        var root = Uuid.Parse("00000000-0000-4000-8000-0000000000d3",
            System.Globalization.CultureInfo.InvariantCulture);
        var key = ProcessKey.ForRoot(ProcessTestHost.Process, root, source);
        await host.Store.CreateIfAbsentAsync(ProcessRecord.Start(key, source, "initial", ProcessTestHost.Intent,
            ["t2"], host.Clock.GetUtcNow()), TestContext.Current.CancellationToken);
        var sweep = host.Provider.GetRequiredService<ProcessSweep>();

        // Act
        var resumed = await sweep.SweepOnceAsync(CancellationToken.None);

        // Assert
        Assert.Equal(1, resumed);
        Assert.Equal(ProcessState.Completed, (await host.Store.ReadAsync(key, TestContext.Current.CancellationToken))!.State);
    }

    [Fact]
    public async Task ShouldLeaveFutureRecordsGivenSweepBeforeDue()
    {
        // Arrange
        await using var host = new ProcessTestHost();
        var record = await host.StartAsync("t1");
        await host.Store.ReplaceAsync(record with { NextDueAt = host.Clock.GetUtcNow().AddMinutes(5) }, record.Version,
            TestContext.Current.CancellationToken);
        var sweep = host.Provider.GetRequiredService<ProcessSweep>();

        // Act
        var resumed = await sweep.SweepOnceAsync(CancellationToken.None);

        // Assert
        Assert.Equal(0, resumed);
        Assert.Empty(host.Recorder.Calls);
    }

    sealed class UnreadableFirstStore(IProcessRecordStore inner) : IProcessRecordStore
    {
        public Task<ProcessRecord?> ReadAsync(ProcessKey key, CancellationToken ct = default) =>
            key == ProcessTestHost.Key ? throw new TimeoutException("The first record cannot be read.")
                : inner.ReadAsync(key, ct);

        public Task<ProcessRecord> CreateIfAbsentAsync(ProcessRecord record, CancellationToken ct = default) =>
            inner.CreateIfAbsentAsync(record, ct);

        public Task<ProcessRecord> ReplaceAsync(ProcessRecord record, long expectedVersion, CancellationToken ct = default) =>
            inner.ReplaceAsync(record, expectedVersion, ct);

        public Task<IReadOnlyList<ProcessKey>> ScanPendingAsync(string processKind, DateTimeOffset dueBefore,
            int limit, CancellationToken ct = default) => inner.ScanPendingAsync(processKind, dueBefore, limit, ct);
    }
}
