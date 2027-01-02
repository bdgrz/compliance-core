using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Applications.Services;
using Badger.Features.Content.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.TechnologyInventory.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Commands;
using Badger.Features.AccessReviews.Handlers;
using Badger.Features.AccessReviews.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Workforce.Models;
namespace Badger.Tests.Features.AccessReviews.Tests;

public sealed class ClassificationPreparationReplayTests
{
    [Fact]
    public async Task ShouldReplayEqualWinnerGivenWorkforcePreparationFailsAfterConcurrentAcceptance()
    {
        // Arrange
        await using var fixture = await AccessReviewFixture.CreateAsync();
        var (populationId, _) = await fixture.AcceptAsync(AccessReviewFixture.StandardFacts());
        var request = fixture.Classify(populationId, "ada", AccessReviewVocabulary.Human, fixture.AdaPersonId);
        await using var scope = fixture.Provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var sources = new ConcurrentWinnerSources(fixture.Sources,
            () => fixture.SendAsync(fixture.ManagerUserId, request));
        var handler = new ClassifyAccessPrincipalHandler(services.GetRequiredService<NativeOperationExecutor>(),
            services.GetRequiredService<IAggregateReader>(), sources, services.GetRequiredService<IImmutableContentStore>(),
            fixture.Clock, services.GetRequiredService<RestrictedApplicationVisibility>());
        var context = new InventoryRequestContext<ClassifyAccessPrincipal>(request,
            ProgramManagementServices.Actor(fixture.ManagerUserId));

        // Act
        var result = await handler.HandleAsync(context, CancellationToken.None);
        var owner = await ProgramManagementServices.HydrateAsync(fixture.Provider,
            new AccessPrincipalClassification(fixture.TenantId, populationId, "ada", request.CommandId));

        // Assert
        Assert.Equal(1, sources.Reads);
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(sources.Winner, result.Value);
        Assert.Equal(1, owner.Revision);
    }

    sealed class ConcurrentWinnerSources(IAccessReviewSources inner,
        Func<Task<AccessPrincipalClassificationView>> commitWinner) : IAccessReviewSources
    {
        public int Reads { get; private set; }
        public AccessPrincipalClassificationView? Winner { get; private set; }

        public async ValueTask<Result<IReadOnlyList<PersonView>>> ListPeopleAsync(Uuid tenantId,
            CancellationToken ct = default)
        {
            Reads++;
            Winner = await commitWinner();
            return Result<IReadOnlyList<PersonView>>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The workforce read became unavailable after an equal request committed.", true));
        }

        public ValueTask<Result<IReadOnlyList<string>>> RelationshipStatusesAsync(Uuid tenantId,
            Uuid personId, CancellationToken ct = default) => inner.RelationshipStatusesAsync(tenantId, personId, ct);

        public ValueTask<Result<ServiceIdentityView>> GetServiceIdentityAsync(Uuid tenantId,
            Uuid serviceIdentityId, CancellationToken ct = default) => inner.GetServiceIdentityAsync(tenantId, serviceIdentityId, ct);

        public ValueTask<Result<IReadOnlyList<Uuid>>> AccessOwnerMembersAsync(Uuid tenantId, Uuid applicationId,
            CancellationToken ct = default) => inner.AccessOwnerMembersAsync(tenantId, applicationId, ct);
    }
}
