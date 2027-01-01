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
using Badger.Features.Programs.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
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
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.Programs.Events;
using Badger.Features.Programs.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Programs.Tests;

[Trait("Category", "CassieIntegration")]
public sealed class ProductClientServiceNativeProjectionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRollBackEntireBatchGivenMissingOrUnboundServiceValue(bool missing)
    {
        // Arrange
        var kv = new InMemoryKvClient();
        var content = new FitzKvImmutableContentStore(kv);
        var tenant = Uuid.CreateVersion4();
        var firstRules = Rules(tenant, "First");
        var secondRules = Rules(tenant, "Second");
        var first = Assert.IsType<ClientServiceCreated>(Assert.Single(await ProductClientServiceSeeds.FactsAsync(content, firstRules)));
        var second = Assert.IsType<ClientServiceCreated>(Assert.Single(await ProductClientServiceSeeds.FactsAsync(content, secondRules)));
        var wrong = missing ? second.Content with { ContentId = Uuid.CreateVersion4() } :
            await content.WriteJsonAsync(tenant.ToString(), Uuid.CreateVersion4(), ProductClientServiceContent.Schema,
                new ProductClientServiceContent("Another service", "Purpose", "Owner"), TestContext.Current.CancellationToken);
        var malformed = second with { Content = wrong };
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieProgramSchema.Statements, ct: TestContext.Current.CancellationToken);
        await using var directory = new CassieClientServiceDirectory(database.Database, content);
        var identity = new CheckpointIdentity("ClientServiceDirectory", EventStreamPattern.ForPattern(tenant.ToString()));
        Exception? failure;

        // Act
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(first, TestContext.Current.CancellationToken);
            failure = await Record.ExceptionAsync(() => directory.ApplyAsync(malformed, TestContext.Current.CancellationToken).AsTask());
        }
        var firstView = await directory.GetAsync(tenant, firstRules.Id, TestContext.Current.CancellationToken);
        var secondView = await directory.GetAsync(tenant, secondRules.Id, TestContext.Current.CancellationToken);
        var firstHistory = await directory.ListRevisionsAsync(tenant, firstRules.Id, 200, null, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsAssignableFrom<ImmutableContentIntegrityException>(failure);
        Assert.Equal(missing, failure is ImmutableContentUnavailableException);
        Assert.Null(firstView);
        Assert.Null(secondView);
        Assert.Null(firstHistory);
    }

    static ProductClientServiceRules Rules(Uuid tenant, string name)
    {
        var rules = new ProductClientServiceRules(tenant, Uuid.CreateVersion4());
        Assert.True(rules.Create(Uuid.CreateVersion4(), name, "Purpose", "Owner", Uuid.CreateVersion4(), "Author",
            DateTimeOffset.UtcNow).IsSuccess);
        return rules;
    }
}
