using System.Security.Claims;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Commands;
using Badger.Features.AccessReviews.Handlers;
using Badger.Features.AccessReviews.Queries;
using Badger.Features.Applications.Aggregates;
using Badger.Features.Providers.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.AccessReviews.Tests;

public sealed class RestrictedAccessPopulationReadTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRespectSystemInstanceGrantGivenPopulationPreview(bool hasGrant)
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var applicationId = Uuid.CreateVersion4();
        var instanceId = Uuid.CreateVersion4();
        var populationId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var memberId = RbacIds.Member(tenantId, userId);
        var now = DateTimeOffset.UtcNow;
        var application = new DeclaredApplication(tenantId, applicationId);
        Assert.True(application.Declare("Payroll", "Run payroll", null, memberId,
            "Manager", now, isRestricted: true).IsSuccess);
        var population = new AccessPopulation(tenantId, populationId);
        Assert.True(population.Open(applicationId, instanceId, 1, now, "Provider export",
            ActorReference.ForMember(memberId, "Manager"), now).IsSuccess);
        var reader = new SourceReader(application, population);
        var visibility = RestrictedApplicationVisibilityFixture.Create(reader,
            allowedScopes: hasGrant
                ? [new AccessGrantScope(AccessGrantScopeKind.SystemInstance, instanceId)]
                : []);
        var handler = new PreviewAccessPopulationHandler(reader, AccessReviewFacts.Content(), visibility);

        // Act
        var result = await handler.HandleAsync(new RequestContext<PreviewAccessPopulation>(
            new PreviewAccessPopulation(tenantId, populationId), Actor(userId)),
            CancellationToken.None);

        // Assert
        Assert.Equal(hasGrant, result.IsSuccess);
        if (!hasGrant)
            Assert.Equal(RequestErrorKind.NotFound, Assert.IsType<RequestError>(result.Error).Kind);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRespectSystemInstanceGrantGivenRestrictedPopulation(bool hasGrant)
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var applicationId = Uuid.CreateVersion4();
        var instanceId = Uuid.CreateVersion4();
        var populationId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var memberId = RbacIds.Member(tenantId, userId);
        var now = DateTimeOffset.UtcNow;
        var application = new DeclaredApplication(tenantId, applicationId);
        Assert.True(application.Declare("Payroll", "Run payroll", null, memberId,
            "Manager", now, isRestricted: true).IsSuccess);
        var population = new AccessPopulation(tenantId, populationId);
        Assert.True(population.Open(applicationId, instanceId, 1, now, "Provider export",
            ActorReference.ForMember(memberId, "Manager"), now).IsSuccess);
        var reader = new SourceReader(application, population);
        var visibility = RestrictedApplicationVisibilityFixture.Create(reader,
            allowedScopes: hasGrant
                ? [new AccessGrantScope(AccessGrantScopeKind.SystemInstance, instanceId)]
                : []);
        var handler = new GetAccessPopulationHandler(reader, AccessReviewFacts.Content(), visibility);

        // Act
        var result = await handler.HandleAsync(new RequestContext<GetAccessPopulation>(
            new GetAccessPopulation(tenantId, populationId), Actor(userId)),
            CancellationToken.None);

        // Assert
        if (hasGrant)
        {
            Assert.True(result.IsSuccess);
            Assert.Equal(instanceId, result.Value.SystemInstanceId);
        }
        else
            Assert.Equal(RequestErrorKind.NotFound, Assert.IsType<RequestError>(result.Error).Kind);
    }

    [Fact]
    public async Task ShouldHidePopulationWriteGivenManagerWithoutRestrictedReadGrant()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var applicationId = Uuid.CreateVersion4();
        var instanceId = Uuid.CreateVersion4();
        var populationId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var memberId = RbacIds.Member(tenantId, userId);
        var now = DateTimeOffset.UtcNow;
        var application = new DeclaredApplication(tenantId, applicationId);
        Assert.True(application.Declare("Payroll", "Run payroll", null, memberId,
            "Manager", now, isRestricted: true).IsSuccess);
        var population = new AccessPopulation(tenantId, populationId);
        Assert.True(population.Open(applicationId, instanceId, 1, now, "Provider export",
            ActorReference.ForMember(memberId, "Manager"), now).IsSuccess);
        var reader = new SourceReader(application, population);
        var handler = new RecordAccessPopulationFactsHandler(null!, reader, AccessReviewFacts.Content(),
            TimeProvider.System, RestrictedApplicationVisibilityFixture.Create(reader));
        var context = new RequestContext<RecordAccessPopulationFacts>(
            new RecordAccessPopulationFacts(Uuid.CreateVersion4(), tenantId, populationId, 1, [], [], [], []),
            Actor(userId));

        // Act
        var result = await handler.HandleAsync(context, CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.NotFound,
            Assert.IsType<RequestError>(result.Error).Kind);
    }

    [Fact]
    public async Task ShouldHidePopulationAcceptanceGivenManagerWithoutRestrictedReadGrant()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var applicationId = Uuid.CreateVersion4();
        var instanceId = Uuid.CreateVersion4();
        var populationId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var memberId = RbacIds.Member(tenantId, userId);
        var now = DateTimeOffset.UtcNow;
        var application = new DeclaredApplication(tenantId, applicationId);
        Assert.True(application.Declare("Payroll", "Run payroll", null, memberId,
            "Manager", now, isRestricted: true).IsSuccess);
        var population = new AccessPopulation(tenantId, populationId);
        Assert.True(population.Open(applicationId, instanceId, 1, now, "Provider export",
            ActorReference.ForMember(memberId, "Manager"), now).IsSuccess);
        var reader = new SourceReader(application, population);
        var handler = new AcceptAccessPopulationHandler(null!, reader, null!, AccessReviewFacts.Content(),
            TimeProvider.System, RestrictedApplicationVisibilityFixture.Create(reader));
        var context = PersonalAccessReviewTransportTests.HttpContext<AcceptAccessPopulation>(
            new AcceptAccessPopulation(Uuid.CreateVersion4(), tenantId, populationId, 1,
                "I attest to this data."),
            Actor(userId));

        // Act
        var result = await handler.HandleAsync(context, CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.NotFound,
            Assert.IsType<RequestError>(result.Error).Kind);
    }

    static ClaimsPrincipal Actor(Uuid userId) => new(new ClaimsIdentity(
        [new Claim("iss", "bdgrz"), new Claim("sub", userId.ToString())], "test"));

    sealed class SourceReader(DeclaredApplication application, AccessPopulation population)
        : IAggregateReader
    {
        public ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate,
            CancellationToken ct = default) where TAggregate : Aggregate =>
            ValueTask.FromResult(aggregate switch
            {
                DeclaredApplication => (TAggregate)(Aggregate)application,
                AccessPopulation => (TAggregate)(Aggregate)population,
                _ => aggregate,
            });
    }
}
