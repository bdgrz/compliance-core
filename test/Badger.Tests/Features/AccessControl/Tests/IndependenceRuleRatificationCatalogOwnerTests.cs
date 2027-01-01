using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Content.Persistence;
using Badger.Features.Kernel.Services;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.Models;
using Badger.Features.Retention.Commands;
using Badger.Tests.Testing;
namespace Badger.Tests.Features.AccessControl.Tests;

public sealed class IndependenceRuleRatificationCatalogOwnerTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldAcceptOnlyOwnRootGivenPreparedFirstRatification(bool foreignCause)
    {
        // Arrange
        await using var fixture = new IndependenceCatalogSourceFixture();
        var (staff, duty, actor, _) = IndependenceCatalogNativeBoundaryTests.Authority();
        var command = Uuid.CreateVersion4();
        var ratificationId = Uuid.CreateVersion4();
        var now = DateTimeOffset.UtcNow;
        var pure = new IndependenceRuleRatificationRules();
        var digest = new string('a', 64);
        var preparedResult = pure.Ratify(command, ratificationId, 1, 1, 0, digest, "Evidence", staff, duty, actor, now);
        Assert.True(preparedResult.IsSuccess);
        var owner = new IndependenceRuleRatificationCatalog(command);
        var scenario = new AggregateScenario<IndependenceRuleRatificationCatalog>(owner);
        var request = new RatifyIndependenceRuleVersion(command, ratificationId, 1, 1, 0, digest, "Evidence", 0);
        var operation = OwnerProvenance.For(owner, command, nameof(RatifyIndependenceRuleVersion), actor,
            owner.Id.ToString(), 0, AuthoredIntentDigest.Compute(request), now) with
        {
            FirstOwner = owner.Stream,
            CausationEventId = foreignCause ? Uuid.CreateVersion4() : null,
        };
        var content = new IndependenceRatificationContent(owner.Stream, command, 1, preparedResult.Value, null);
        var reference = await fixture.Content.WriteJsonAsync(IndependenceCatalogContent.Realm, Uuid.CreateVersion4(), IndependenceCatalogContent.RatificationSchema, content, ct: TestContext.Current.CancellationToken);
        var frozen = await IndependenceCatalogContent.FreezeResultAsync(fixture.Content,
            IndependenceCatalogContent.RatificationResultSchema, content.Ratification, TestContext.Current.CancellationToken);
        var first = await FirstResponses.FreezeAsync(fixture.Content, IndependenceCatalogContent.Realm, frozen.Response,
            TestContext.Current.CancellationToken);
        var history = Array.Empty<IndependenceRatificationHistoryRead>();
        var fact = new IndependenceRuleRatificationRecorded(IndependenceCatalogContent.Header(content), reference, 1,
            operation, first, frozen.Result);

        // Act
        var result = owner.Append(fact, content, history, 0, 0);

        // Assert
        Assert.Equal(!foreignCause, result.IsSuccess);
        if (foreignCause)
            Assert.Empty(scenario.PendingEvents);
        else
            Assert.Single(scenario.PendingEvents);
        Assert.Equal(foreignCause ? 0L : 1L, owner.Sequence);
    }
}
