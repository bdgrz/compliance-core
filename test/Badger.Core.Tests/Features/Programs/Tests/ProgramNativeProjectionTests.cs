using Badger.Features.Programs.Projections;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Persistence;
using Badger.Features.Content.Services;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.Programs.Events;
using Badger.Features.Programs.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Programs.Tests;

[Trait("Category", "CassieIntegration")]
public sealed class ProgramNativeProjectionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRollBackWholeProjectionBatchGivenMissingOrUnboundAuthoredValue(bool missing)
    {
        // Arrange
        var kv = new InMemoryKvClient();
        var content = new FitzKvImmutableContentStore(kv);
        var tenant = Uuid.CreateVersion4();
        var firstId = Uuid.CreateVersion4();
        var secondId = Uuid.CreateVersion4();
        var first = Assert.IsType<ProgramCreated>(await ProgramSeeds.CreatedAsync(content, tenant, firstId, "First",
            Plan(), Uuid.CreateVersion4(), "Author", DateTimeOffset.UtcNow));
        var second = Assert.IsType<ProgramCreated>(await ProgramSeeds.CreatedAsync(content, tenant, secondId, "Second",
            Plan(), Uuid.CreateVersion4(), "Author", DateTimeOffset.UtcNow));
        var wrong = missing ? second.Content with { ContentId = Uuid.CreateVersion4() } :
            await content.WriteJsonAsync(tenant.ToString(), Uuid.CreateVersion4(), ProgramContent.Schema, new ProgramContent("Another value", Plan()), TestContext.Current.CancellationToken);
        var invalid = second with { Content = wrong };
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieProgramSchema.Statements, TestContext.Current.CancellationToken);
        await using var directory = new CassieProgramDirectory(database.Database, content);
        var identity = new CheckpointIdentity("ProgramDirectory", EventStreamPattern.ForPattern(tenant.ToString()));
        Exception? failure;

        // Act
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(first, TestContext.Current.CancellationToken);
            failure = await Record.ExceptionAsync(() => directory.ApplyAsync(invalid, TestContext.Current.CancellationToken).AsTask());
        }
        var firstRow = await directory.GetAsync(tenant, firstId, TestContext.Current.CancellationToken);
        var secondRow = await directory.GetAsync(tenant, secondId, TestContext.Current.CancellationToken);
        var revisions = await directory.ListRevisionsAsync(tenant, firstId, 200, null, TestContext.Current.CancellationToken);
        var checkpoint = await directory.LoadCheckpointAsync(tenant, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsAssignableFrom<ImmutableContentIntegrityException>(failure);
        Assert.Equal(missing, failure is ImmutableContentUnavailableException);
        Assert.Null(firstRow);
        Assert.Null(secondRow);
        Assert.Null(revisions);
        Assert.Equal(ProjectionCheckpoint.Start, checkpoint);
    }

    static ProgramPlan Plan() => new(null, null, null, null, null, null);
}
