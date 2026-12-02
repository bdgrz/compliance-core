using Bdgrz.Compliance.Hosting.Persistence;
using System.Text;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Bdgrz.Compliance.Features.AccessControl.Services;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.AuditPackages.Rules;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.SourceFacts.Models;
using Bdgrz.Compliance.Features.Tenants.Processes;
using Bdgrz.Compliance.Tests.Features.AccessControl.Tests;
using Bdgrz.Compliance.Tests.Features.AuditPackages.Tests;
using Bdgrz.Compliance.Tests.Features.Evaluations.Tests;
using Bdgrz.Compliance.Tests.Features.PolicyDistribution.Tests;
using Bdgrz.Compliance.Tests.Features.SystemDescription.Tests;
using Bdgrz.Compliance.Tests.Features.Tenants.Tests;
using Bdgrz.Compliance.Features.Exports.Commands;
using Bdgrz.Compliance.Features.Providers.Projections;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
namespace Bdgrz.Compliance.Tests.Hosting.Persistence;

public sealed class KvPersistenceFrameTests
{
    const string Route = "kv://bdgrz/records/évidence";

    [Theory]
    [InlineData("get")]
    [InlineData("delete")]
    [InlineData("delete_range")]
    [InlineData("scan")]
    public async Task ShouldRejectBeforeForwardingGivenOversizedKeyOperation(string operation)
    {
        // Arrange
        var inner = new InMemoryKvClient();
        await using var transaction = await Guard(inner).BeginAsync(Route, ct: TestContext.Current.CancellationToken);
        var recorded = inner.Operations.Count;
        var key = new byte[70_000];

        // Act
        var failure = await Record.ExceptionAsync(async () =>
        {
            switch (operation)
            {
                case "get":
                    _ = await transaction.GetAsync(key, TestContext.Current.CancellationToken);
                    break;
                case "delete":
                    await transaction.DeleteAsync(key, TestContext.Current.CancellationToken);
                    break;
                case "delete_range":
                    await transaction.DeleteRangeAsync(key, key, TestContext.Current.CancellationToken);
                    break;
                default:
                    _ = await transaction.ScanAsync(new KvScanQuery(StartKey: key, EndKey: key, Limit: 1), TestContext.Current.CancellationToken);
                    break;
            }
        });

        // Assert
        Assert.IsType<KvFrameSizeException>(failure);
        Assert.Equal(recorded, inner.Operations.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRejectWriteBeforeMutationGivenValueExceedsCompleteOperationLimit(bool insert)
    {
        // Arrange
        var inner = new InMemoryKvClient();
        var client = Guard(inner);
        await using var transaction = await client.BeginAsync(Route, ct: TestContext.Current.CancellationToken);
        var key = Encoding.UTF8.GetBytes("clé");
        var value = new byte[ushort.MaxValue - Encoding.UTF8.GetByteCount(Route) - key.Length - 20 + 1];

        // Act
        var failure = await Record.ExceptionAsync(() => insert
            ? transaction.InsertAsync(key, value, TestContext.Current.CancellationToken) : transaction.PutAsync(key, value, TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<KvFrameSizeException>(failure);
        Assert.DoesNotContain(inner.Operations, operation => operation.Operation is KvTestOperation.Put or KvTestOperation.Insert);
        Assert.Empty(inner.Snapshot(Route));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldCommitExactBoundaryValueGivenUnicodeRouteAndKey(bool insert)
    {
        // Arrange
        var inner = new InMemoryKvClient();
        var client = Guard(inner);
        var key = Encoding.UTF8.GetBytes("clé");
        var value = new byte[ushort.MaxValue - Encoding.UTF8.GetByteCount(Route) - key.Length - 20];

        // Act
        await using (var transaction = await client.BeginAsync(Route, ct: TestContext.Current.CancellationToken))
        {
            Assert.Equal(Route, transaction.Route);
            if (insert)
                await transaction.InsertAsync(key, value, TestContext.Current.CancellationToken);
            else
                await transaction.PutAsync(key, value, TestContext.Current.CancellationToken);
            await transaction.CommitAsync(KvDurability.Sync, TestContext.Current.CancellationToken);
        }
        await using var read = await client.BeginAsync(Route, KvMode.ReadOnly, TestContext.Current.CancellationToken);
        var result = await read.GetAsync(key, TestContext.Current.CancellationToken);

        // Assert
        var storedValue = result switch
        {
            KvFound found => found.Value.ToArray(),
            KvNotFound => throw new InvalidOperationException("The written KV value was not found."),
        };
        Assert.Equal(value, storedValue);
        var operation = PinnedFitzFrameTests.OperationPayload(false, Encoding.UTF8.GetBytes(Route), key, storedValue);
        Assert.Equal(ushort.MaxValue + FitzLimits.MinFrameSize,
            PinnedFitzFrameTests.Encode(insert ? "KvInsert" : "KvPut", operation).Length);
    }

    [Fact]
    public async Task ShouldHonorCancellationBeforeWriteGivenCanceledOperation()
    {
        // Arrange
        var inner = new InMemoryKvClient();
        var client = Guard(inner);
        await using var transaction = await client.BeginAsync(Route, ct: TestContext.Current.CancellationToken);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        // Act
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            transaction.PutAsync("key"u8.ToArray(), new byte[70_000], canceled.Token));

        // Assert
        Assert.Empty(inner.Snapshot(Route));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    public async Task ShouldEnforceScanBoundaryGivenExclusiveStartOption(bool exclusive, int excess)
    {
        // Arrange
        var inner = new InMemoryKvClient();
        await using var transaction = await Guard(inner).BeginAsync(Route, ct: TestContext.Current.CancellationToken);
        var key = new byte[ushort.MaxValue - Encoding.UTF8.GetByteCount(Route) - 20 + excess];
        var query = new KvScanQuery(StartKey: key, StartExclusive: exclusive);

        // Act
        var failure = await Record.ExceptionAsync(async () => await transaction.ScanAsync(query, TestContext.Current.CancellationToken));

        // Assert
        if (excess == 0)
        {
            Assert.Null(failure);
            Assert.Contains(inner.Operations, operation => operation.Operation == KvTestOperation.Scan);
        }
        else
        {
            Assert.IsType<KvFrameSizeException>(failure);
            Assert.DoesNotContain(inner.Operations, operation => operation.Operation == KvTestOperation.Scan);
        }
    }

    static PersistenceKvClient Guard(IKvClient inner) => new(inner);
}
