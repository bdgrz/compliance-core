using System.Runtime.CompilerServices;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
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
using Badger.Tests.Features.NamedRecords.Tests;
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
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessReviews.Commands;
using Badger.Features.AccessReviews.Events;
using Badger.Features.AccessReviews.Handlers;
using Badger.Features.AccessReviews.Models;
using Badger.Features.AccessReviews.Readers;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.Features.AccessReviews.Tests;

public sealed class AccessExpectationIdentityTests
{
    [Fact]
    public async Task ShouldRefuseAmbiguousApprovalGivenSameSuccessorIdAdmittedOnIndependentLines()
    {
        // Arrange
        await using var fixture = await AccessReviewFixture.CreateAsync();
        var (first, _, firstCommand, _) = await SeedConcurrentIdentityAsync(fixture);
        var command = fixture.Approve(firstCommand.ExpectationId, first.Revision);
        await using var scope = fixture.Provider.CreateAsyncScope();
        var handler = ActivatorUtilities.CreateInstance<ApproveAccessExpectationHandler>(scope.ServiceProvider);
        var context = new Cntryl.Portia.RequestContext<ApproveAccessExpectation>(command,
            new RequestDispatchContext(ProgramManagementServices.Actor(fixture.ApproverUserId),
                new HttpInvocation("PUT", "/access-expectations/approval", "/access-expectations/approval", "identity-test")));

        // Act
        var result = await handler.HandleAsync(context, CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess, "A scoped identity with two authoritative first owners must never choose the first one.");
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.False(result.Error!.IsTransient);
    }

    [Fact]
    public async Task ShouldReplayEachOriginalProposalGivenSameScopedIdentityOnIndependentFirstOwners()
    {
        // Arrange
        await using var fixture = await AccessReviewFixture.CreateAsync();
        var (first, second, firstCommand, secondCommand) = await SeedConcurrentIdentityAsync(fixture);
        await using var scope = fixture.Provider.CreateAsyncScope();
        var handler = ActivatorUtilities.CreateInstance<ProposeAccessExpectationHandler>(scope.ServiceProvider);

        // Act
        var firstRetry = await handler.HandleAsync(new InventoryRequestContext<ProposeAccessExpectation>(firstCommand,
            ProgramManagementServices.Actor(fixture.ManagerUserId)), CancellationToken.None);
        var secondRetry = await handler.HandleAsync(new InventoryRequestContext<ProposeAccessExpectation>(secondCommand,
            ProgramManagementServices.Actor(fixture.ManagerUserId)), CancellationToken.None);

        // Assert
        Assert.True(firstRetry.IsSuccess, firstRetry.Error?.Message);
        Assert.True(secondRetry.IsSuccess, secondRetry.Error?.Message);
        Assert.Equal(first, firstRetry.Value);
        Assert.Equal(second, secondRetry.Value);
        Assert.NotEqual(first.SupersedesExpectationId, second.SupersedesExpectationId);
    }

    static async Task<(AccessExpectationView First, AccessExpectationView Second,
        ProposeAccessExpectation FirstCommand, ProposeAccessExpectation SecondCommand)> SeedConcurrentIdentityAsync(
        AccessReviewFixture fixture)
    {
        var parameters = new AccessExpectationParameters(PrincipalKind: "access_token");
        var rootA = await fixture.ApprovedExpectationAsync(AccessReviewVocabulary.ForbiddenPrincipalKind, parameters);
        var rootB = await fixture.ApprovedExpectationAsync(AccessReviewVocabulary.ForbiddenPrincipalKind, parameters);
        var shared = Uuid.CreateVersion4();
        var first = fixture.Propose(AccessReviewVocabulary.ForbiddenPrincipalKind, parameters, revision: rootA.Revision,
            expectationId: shared, supersedes: rootA.ExpectationId, effectiveFrom: AccessReviewFixture.Observed);
        var second = fixture.Propose(AccessReviewVocabulary.ForbiddenPrincipalKind, parameters, revision: rootB.Revision,
            expectationId: shared, supersedes: rootB.ExpectationId, effectiveFrom: AccessReviewFixture.Observed);
        var admittedA = await fixture.SendAsync(fixture.ManagerUserId, first);
        await using var scope = fixture.Provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        // Both first owners can legally append after discovery ran before either candidate was visible. Hide only
        // the other admission from this command's scoped discovery; actual native preparation/append use real sources.
        var discovery = new AccessExpectationsReader(services.GetRequiredService<IAggregateReader>(),
            new BeforeOtherAdmission(services.GetRequiredService<IDomainEventReader>(), shared),
            services.GetRequiredService<Badger.Features.Content.Contracts.IImmutableContentStore>());
        var handler = ActivatorUtilities.CreateInstance<ProposeAccessExpectationHandler>(services, discovery);
        var admittedB = await handler.HandleAsync(new InventoryRequestContext<ProposeAccessExpectation>(second,
            ProgramManagementServices.Actor(fixture.ManagerUserId)), CancellationToken.None);
        Assert.True(admittedB.IsSuccess, admittedB.Error?.Message);
        return (admittedA, admittedB.Value, first, second);
    }

    sealed class BeforeOtherAdmission(IDomainEventReader inner, Uuid shared) : IDomainEventReader
    {
        public IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamAddress address, ulong fromOffset,
            CancellationToken ct = default) => inner.ReadAsync(address, fromOffset, ct);
        public async IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamPattern pattern, EventCursor cursor,
            [EnumeratorCancellation] CancellationToken ct = default)
        {
            await foreach (var record in inner.ReadAsync(pattern, cursor, ct).ConfigureAwait(false))
                if (record.Event is not AccessExpectationProposed proposed || proposed.Operation.LogicalId != shared)
                    yield return record;
        }
    }
}
