using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Retention.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Commands;
using Badger.Features.AccessReviews.Events;
using Badger.Features.AccessReviews.Handlers;
using Badger.Features.AccessReviews.Models;
using Badger.Features.AccessReviews.Readers;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.AccessReviews.Tests;

public sealed class AccessExpectationPreparationReplayTests
{
    [Fact]
    public async Task ShouldReplayEqualProposedWinnerGivenLosingContentFreezeFailsAfterConcurrentAdmission()
    {
        // Arrange
        await using var fixture = await AccessReviewFixture.CreateAsync();
        var request = fixture.Propose(AccessReviewVocabulary.ForbiddenPrincipalKind,
            new AccessExpectationParameters(PrincipalKind: "access_token"));
        await using var scope = fixture.Provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        AccessExpectationView? winner = null;
        var store = new LosingStore(services.GetRequiredService<IImmutableContentStore>(), async () =>
            winner = await fixture.SendAsync(fixture.ManagerUserId, request));
        var operations = new NativeOperationExecutor(services.GetRequiredService<IAggregateReader>(),
            services.GetRequiredService<IAggregateExecutor>(), store);
        var handler = ActivatorUtilities.CreateInstance<ProposeAccessExpectationHandler>(services, operations, store);
        var context = new InventoryRequestContext<ProposeAccessExpectation>(request,
            ProgramManagementServices.Actor(fixture.ManagerUserId));
        Result<AccessExpectationView> result = default;

        // Act
        var error = await Record.ExceptionAsync(async () => result = await handler.HandleAsync(context, CancellationToken.None));
        var owner = await ProgramManagementServices.HydrateAsync(fixture.Provider,
            new AccessExpectation(fixture.TenantId, request.ExpectationId));

        // Assert
        Assert.Null(error);
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(winner, result.Value);
        Assert.Equal(1, owner.Revision);
        Assert.Equal(1, store.CompetingAdmissions);
    }

    [Fact]
    public async Task ShouldReplayOriginalProposalGivenLaterSuccessorBodyUnavailable()
    {
        // Arrange
        await using var fixture = await AccessReviewFixture.CreateAsync();
        var parameters = new AccessExpectationParameters(PrincipalKind: "access_token");
        var request = fixture.Propose(AccessReviewVocabulary.ForbiddenPrincipalKind, parameters);
        var first = await fixture.SendAsync(fixture.ManagerUserId, request);
        var approved = await fixture.SendAsync(fixture.ApproverUserId, fixture.Approve(first.ExpectationId, first.Revision));
        var successor = await fixture.SendAsync(fixture.ManagerUserId, fixture.Propose(
            AccessReviewVocabulary.ForbiddenPrincipalKind, parameters, revision: approved.Revision,
            supersedes: first.ExpectationId, rationale: "Later independent successor.",
            effectiveFrom: AccessReviewFixture.Observed));
        await using var scope = fixture.Provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var reader = services.GetRequiredService<IAggregateReader>();
        var events = services.GetRequiredService<IDomainEventReader>();
        ImmutableContentRef? unavailable = null;
        var stream = new AccessExpectation(fixture.TenantId, first.ExpectationId).Stream;
        await foreach (var record in events.ReadAsync(stream, 0, CancellationToken.None))
            if (record.Event is AccessExpectationProposed proposal && proposal.Operation.LogicalId == successor.ExpectationId)
                unavailable = proposal.ExpectationContent;
        Assert.NotNull(unavailable);
        var store = new MissingSuccessorStore(services.GetRequiredService<IImmutableContentStore>(), unavailable);
        var expectations = new AccessExpectationsReader(reader, events, store);
        var operations = new NativeOperationExecutor(reader, services.GetRequiredService<IAggregateExecutor>(), store);
        var handler = ActivatorUtilities.CreateInstance<ProposeAccessExpectationHandler>(services, operations, expectations, store);
        var context = new InventoryRequestContext<ProposeAccessExpectation>(request,
            ProgramManagementServices.Actor(fixture.ManagerUserId));
        Result<AccessExpectationView> replay = default;

        // Act
        var error = await Record.ExceptionAsync(async () => replay = await handler.HandleAsync(context, CancellationToken.None));
        var saved = await ProgramManagementServices.HydrateAsync(fixture.Provider,
            new AccessExpectation(fixture.TenantId, first.ExpectationId));

        // Assert
        Assert.Null(error);
        Assert.True(replay.IsSuccess, replay.Error?.Message);
        Assert.Equal(first, replay.Value);
        Assert.Equal(3, saved.Revision);
        Assert.Equal(0, store.BlockedReads);
    }

    sealed class MissingSuccessorStore(IImmutableContentStore inner, ImmutableContentRef missing) : IImmutableContentStore
    {
        public int BlockedReads { get; private set; }
        public Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid contentId, string schema,
            string mediaType, ReadOnlyMemory<byte> bytes, CancellationToken ct = default) =>
            inner.WriteVerifiedAsync(realm, contentId, schema, mediaType, bytes, ct);
        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference,
            CancellationToken ct = default)
        {
            if (reference == missing)
            {
                BlockedReads++;
                throw new ImmutableContentUnavailableException("The later successor body is temporarily missing.");
            }
            return inner.ReadVerifiedAsync(realm, reference, ct);
        }
    }

    sealed class LosingStore(IImmutableContentStore inner, Func<Task> admit) : IImmutableContentStore
    {
        bool _armed = true;
        public int CompetingAdmissions { get; private set; }
        public async Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid contentId, string schema,
            string mediaType, ReadOnlyMemory<byte> bytes, CancellationToken ct = default)
        {
            if (_armed && schema == AccessReviewContent.ExpectationSchema)
            {
                _armed = false;
                await admit();
                CompetingAdmissions++;
                throw new ImmutableContentUnavailableException("The losing expectation candidate write was unavailable.");
            }
            return await inner.WriteVerifiedAsync(realm, contentId, schema, mediaType, bytes, ct);
        }
        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference,
            CancellationToken ct = default) => inner.ReadVerifiedAsync(realm, reference, ct);
    }
}
