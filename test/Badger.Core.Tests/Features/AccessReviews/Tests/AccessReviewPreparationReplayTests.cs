using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Features.AccessReviews.Commands;
using Badger.Features.AccessReviews.Handlers;
using Badger.Features.AccessReviews.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Handlers;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.Features.AccessReviews.Tests;

public sealed class AccessReviewPreparationReplayTests
{
    [Fact]
    public async Task ShouldReplayEqualDecisionWinnerGivenLosingManifestFreezeUnavailableAfterConcurrentAdmission()
    {
        // Arrange
        await using var fixture = await AccessReviewFixture.CreateAsync();
        var (campaignId, selected) = await AccessReviewBulkDecisionTests.LaunchedAsync(fixture);
        var command = fixture.Decision(campaignId, selected[0], 1, "keep", "The original personal decision.");
        await using var scope = fixture.Provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        AccessDecisionView? winner = null;
        var store = new LosingStore(services.GetRequiredService<IImmutableContentStore>(), async () =>
            winner = await fixture.SendAsync(fixture.ReviewerUserId, command));
        var native = new NativeOperationExecutor(services.GetRequiredService<IAggregateReader>(),
            services.GetRequiredService<IAggregateExecutor>(), store);
        var handler = ActivatorUtilities.CreateInstance<RecordAccessDecisionHandler>(services, native, store);
        var context = new Cntryl.Portia.RequestContext<RecordAccessDecision>(command,
            new RequestDispatchContext(ProgramManagementServices.Actor(fixture.ReviewerUserId),
                new HttpInvocation("PUT", "/access-review/decision", "/access-review/decision", "replay-test")));
        Result<AccessDecisionView> replay = default;

        // Act
        var error = await Record.ExceptionAsync(async () => replay = await handler.HandleAsync(context, CancellationToken.None));
        var saved = await fixture.ItemAsync(campaignId, selected[0]);

        // Assert
        Assert.Null(error);
        Assert.True(replay.IsSuccess, replay.Error?.Message);
        Assert.Equal(winner, replay.Value);
        Assert.Equal(2, saved.Revision);
        Assert.Equal(1, store.CompetingAdmissions);
    }

    sealed class LosingStore(IImmutableContentStore inner, Func<Task> admit) : IImmutableContentStore
    {
        bool _armed = true;
        public int CompetingAdmissions { get; private set; }
        public async Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid contentId, string schema,
            string mediaType, ReadOnlyMemory<byte> bytes, CancellationToken ct = default)
        {
            if (_armed && schema == AccessReviewContent.DecisionsSchema)
            {
                _armed = false;
                await admit();
                CompetingAdmissions++;
                throw new ImmutableContentUnavailableException("The losing decision manifest write was unavailable.");
            }
            return await inner.WriteVerifiedAsync(realm, contentId, schema, mediaType, bytes, ct);
        }
        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference,
            CancellationToken ct = default) => inner.ReadVerifiedAsync(realm, reference, ct);
    }
}
