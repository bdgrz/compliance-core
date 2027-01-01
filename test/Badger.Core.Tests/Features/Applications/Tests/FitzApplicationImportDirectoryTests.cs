using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Readers;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Operations.History;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Applications.Aggregates;
using Badger.Features.Applications.Commands;
using Badger.Features.Applications.Events;
using Badger.Features.Applications.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.UserIdentities.Aggregates;
namespace Badger.Tests.Features.Applications.Tests;

public sealed class FitzApplicationImportDirectoryTests
{
    [Fact]
    public async Task ShouldPageAllRowsWithoutTenantDisclosureGivenTwoHundredRowBatch()
    {
        // Arrange
        var directory = new FitzApplicationImportDirectory(new InMemoryKvClient());
        var tenantId = Uuid.CreateVersion4();
        var otherTenantId = Uuid.CreateVersion4();
        var batchId = Uuid.CreateVersion4();
        var identity = Checkpoint(tenantId);
        await using (var projection = await directory.BeginAsync(
                         new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await Stage(directory, tenantId, batchId, 200);
            await projection.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        // Act
        var first = await directory.ListRowsAsync(tenantId, batchId, 137, null, TestContext.Current.CancellationToken);
        var second = await directory.ListRowsAsync(tenantId, batchId, 137, first.NextCursor, TestContext.Current.CancellationToken);
        var alienBatch = await directory.GetAsync(otherTenantId, batchId, TestContext.Current.CancellationToken);
        var alienRows = await directory.ListRowsAsync(otherTenantId, batchId, 200, null, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(137, first.Items.Length);
        Assert.Equal(63, second.Items.Length);
        Assert.Equal(Enumerable.Range(1, 200), first.Items.Concat(second.Items)
            .Select(row => row.RowNumber));
        Assert.Null(alienBatch);
        Assert.Empty(alienRows.Items);
        Assert.Equal(200, (await directory.GetAsync(tenantId, batchId, TestContext.Current.CancellationToken))?.RowCount);
    }

    [Fact]
    public async Task ShouldLeaveNoBatchOrRowsGivenAbortedProjectionBatch()
    {
        // Arrange
        var directory = new FitzApplicationImportDirectory(new InMemoryKvClient());
        var tenantId = Uuid.CreateVersion4();
        var batchId = Uuid.CreateVersion4();

        // Act
        await using (var projection = await directory.BeginAsync(
                         new ProjectionBatchContext(Checkpoint(tenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await Stage(directory, tenantId, batchId, 3);
        }
        var missing = await directory.GetAsync(tenantId, batchId, TestContext.Current.CancellationToken);
        var missingRows = await directory.ListRowsAsync(tenantId, batchId, 200, null, TestContext.Current.CancellationToken);
        await using (var retry = await directory.BeginAsync(
                         new ProjectionBatchContext(Checkpoint(tenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await Stage(directory, tenantId, batchId, 3);
            await retry.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        // Assert
        Assert.Null(missing);
        Assert.Empty(missingRows.Items);
        Assert.Equal(3, (await directory.GetAsync(tenantId, batchId, TestContext.Current.CancellationToken))?.RowCount);
        Assert.Equal(3, (await directory.ListRowsAsync(tenantId, batchId, 200, null, TestContext.Current.CancellationToken)).Items.Length);
    }

    static CheckpointIdentity Checkpoint(Uuid tenantId) => new(
        "ApplicationImportDirectoryV1", EventStreamPattern.ForPattern(tenantId.ToString()));

    static ValueTask Stage(FitzApplicationImportDirectory directory, Uuid tenantId, Uuid batchId, int rowCount)
    {
        var rows = Enumerable.Range(1, rowCount)
            .Select(number => new ApplicationImportStagedRow(Uuid.CreateVersion4(), number,
                $"record-{number}", $"Application {number}", "Purpose", null, []))
            .ToArray();
        var stream = new EventStreamAddress(tenantId.ToString(), ApplicationImportBatch.Area, batchId.ToString());
        var content = new ImmutableContentRef(Uuid.CreateVersion4(), new string('0', 64), 2, "application/json",
            ApplicationImportRowsManifest.Schema);
        var staged = new ApplicationImportStaged(tenantId, batchId, Uuid.CreateVersion4(), "source", "primary",
            "partial", new string('A', 64), content, Uuid.CreateVersion4(), "Manager", DateTimeOffset.UtcNow,
            new OperationProvenance(Uuid.CreateVersion4(), Uuid.CreateVersion4(), null, "StageApplicationImport",
                ActorReference.ForSystemProcess("test", "test"), stream, "initial", null, new string('0', 64),
                DateTimeOffset.UtcNow, stream, stream), content, content, rowCount, 0);
        return directory.ApplyStagedAsync(staged, rows);
    }
}
