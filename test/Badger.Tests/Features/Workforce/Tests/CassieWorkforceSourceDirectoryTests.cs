using Badger.Features.Workforce.Projections;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Workforce.Readers;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Providers.Handlers;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Events;
using Badger.Features.Workforce.Models;
namespace Badger.Tests.Features.Workforce.Tests;

[Collection("Cassie test server")]
[Trait("Category", "CassieIntegration")]
public sealed class CassieWorkforceSourceDirectoryTests
{
    [Fact]
    public async Task ShouldRetainAcceptedSourceProvenanceAndIsolateTenantGivenProjectedDecision()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieWorkforceSchema.Statements, ct: TestContext.Current.CancellationToken);
        await using var directory = new CassieWorkforceSourceDirectory(database.Database);
        var tenantId = Uuid.CreateVersion4();
        var targetId = Uuid.CreateVersion4();
        var observationId = Uuid.CreateVersion4();
        var actor = ActorReference.ForMember(Uuid.CreateVersion4(), "Author");
        var now = DateTimeOffset.UtcNow;
        var source = new WorkforceSourceIdentity("hris", "system", "100", "v1");
        var facts = new WorkforceSourceFacts(Person: new WorkforcePersonSourceFacts("Ada", null));
        var decision = new WorkforceSourceDecision("accepted", "Matches HRIS", 2, actor, now);
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(
                         new CheckpointIdentity("WorkforceSourcesV1",
                             EventStreamPattern.ForPattern(tenantId.ToString(), "workforce-source-observations")),
                         ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(new WorkforceSourceObserved(tenantId, observationId, source,
                "person", targetId, 1, facts, now, actor, now), TestContext.Current.CancellationToken);
            await directory.ApplyAsync(new WorkforceSourceReconciled(tenantId, observationId, 2, decision), TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        // Act
        var found = await directory.GetAsync(tenantId, observationId, TestContext.Current.CancellationToken);
        var page = await directory.ListAsync(tenantId, "person", targetId, 50, null, TestContext.Current.CancellationToken);
        var alien = await directory.GetAsync(Uuid.CreateVersion4(), observationId, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(source, found!.Source);
        Assert.Equal(facts, found.Facts);
        Assert.Equal(decision, found.Decision);
        Assert.Equal(2, found.Revision);
        Assert.Equal(found, Assert.Single(page.Items));
        Assert.Null(alien);
    }
}
