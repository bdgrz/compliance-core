using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.Processes.Processes;
using Badger.Features.TechnologyInventory.Readers;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.AccessControl.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.TechnologyInventory.Models;
namespace Badger.Tests.Features.TechnologyInventory.Tests;

public sealed class FitzTechnologyInventoryDirectoryTests
{
    static readonly DateTimeOffset Now = new(2026, 9, 30, 12, 0, 0, TimeSpan.Zero);
    static readonly ActorReference Author = ActorReference.ForMember(Uuid.CreateVersion4(), "Author");

    [Fact]
    public async Task ShouldProjectCurrentAndHistoryAndIsolateTenantsGivenAssetRevisions()
    {
        // Arrange
        var directory = new FitzTechnologyInventoryDirectory(new InMemoryKvClient());
        var tenantId = Uuid.CreateVersion4();
        var assetId = Uuid.CreateVersion4();
        var first = new InformationAssetContent("Customer PII", "confidential", "M0-D16",
            Uuid.CreateVersion4(), null, "active");
        var second = first with { Classification = "restricted" };

        // Act
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(
                         Identity(tenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(InventoryFacts.AssetFact(tenantId, assetId, 1,
                first, Author, Now), TestContext.Current.CancellationToken);
            await directory.ApplyAsync(InventoryFacts.AssetFact(tenantId, assetId, 2,
                second, Author, Now.AddMinutes(1)), TestContext.Current.CancellationToken);
            await Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await directory.ApplyAsync(InventoryFacts.AssetFact(tenantId,
                    assetId, 4, second, Author, Now), TestContext.Current.CancellationToken));
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        var current = await directory.GetAssetAsync(tenantId, assetId, TestContext.Current.CancellationToken);
        var history = await directory.ListAssetRevisionsAsync(tenantId, assetId, 50, null, TestContext.Current.CancellationToken);
        var listed = await directory.ListAssetsAsync(tenantId, 50, null, TestContext.Current.CancellationToken);
        var alien = await directory.ListAssetsAsync(Uuid.CreateVersion4(), 50, null, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(current);
        Assert.Equal(2, current.Revision);
        Assert.Equal("restricted", current.Content.Classification);
        Assert.Equal("manual", current.SourceKind);
        Assert.Equal([1L, 2L], history.Items.Select(static item => item.Revision));
        Assert.Equal("confidential", history.Items[0].Content.Classification);
        Assert.Single(listed.Items);
        Assert.Empty(alien.Items);
    }

    static CheckpointIdentity Identity(Uuid tenantId) =>
        new(FitzTechnologyInventoryDirectory.ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString(), "technology-inventory"));
}
