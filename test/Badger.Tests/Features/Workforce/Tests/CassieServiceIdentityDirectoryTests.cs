using Badger.Features.Workforce.Projections;
using Badger.Tests.Testing;
using System.Security.Claims;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Workforce.Readers;
using Badger.Features.Workforce.Services;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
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
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.AccessControl.Events;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Commands;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Events;
using Badger.Features.Workforce.Handlers;
using Badger.Features.Workforce.Models;
using Badger.Features.Workforce.Queries;
namespace Badger.Tests.Features.Workforce.Tests;

[Collection("Cassie test server")]
[Trait("Category", "CassieIntegration")]
public sealed class CassieServiceIdentityDirectoryTests
{
    static readonly DateTimeOffset Now = new(2026, 9, 30, 12, 0, 0, TimeSpan.Zero);
    static readonly DateOnly Today = new(2026, 9, 30);
    static readonly ActorReference Author = ActorReference.ForMember(Uuid.CreateVersion4(), "Author");

    [Fact]
    public async Task ShouldListOnlyUnownedWorkGivenExpiredReviewAndEndedOwner()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieWorkforceSchema.Statements, ct: TestContext.Current.CancellationToken);
        await using var identities = new CassieServiceIdentityDirectory(database.Database);
        await using var roster = new CassieWorkforceObservationDirectory(database.Database);
        var tenantId = Uuid.CreateVersion4();
        var active = Uuid.CreateVersion4();
        var leaver = Uuid.CreateVersion4();
        await ApplyRosterAsync(roster, tenantId, Relationship(tenantId, active, "E-1", "active"),
            Relationship(tenantId, leaver, "E-2", "ended"));
        var owned = Recorded(tenantId, "a-owned", active, Today.AddMonths(3));
        var expired = Recorded(tenantId, "b-expired", active, Today.AddMonths(3));
        var orphaned = Recorded(tenantId, "c-orphaned", leaver, Today.AddMonths(3));
        await ApplyAsync(identities, tenantId, owned, expired, orphaned);
        var handler = Handler(identities, roster, new FixedClock(Now.AddMonths(4)));
        var laterHandler = Handler(identities, roster, new FixedClock(Now));

        // Act
        var afterReview = await handler.HandleAsync(Context(tenantId, true), CancellationToken.None);
        var beforeReview = await laterHandler.HandleAsync(Context(tenantId, null),
            CancellationToken.None);
        var alien = await laterHandler.HandleAsync(Context(Uuid.CreateVersion4(), null),
            CancellationToken.None);

        // Assert
        Assert.Equal(["a-owned", "b-expired", "c-orphaned"],
            afterReview.Value.Items.Select(item => item.DisplayName));
        Assert.Equal(["owner_relationship_ended", "review_expired"],
            afterReview.Value.Items[2].UnownedReasons);
        Assert.Equal([false, false, true], beforeReview.Value.Items.Select(item => item.Unowned));
        Assert.Empty(alien.Value.Items);
    }

    [Fact]
    public async Task ShouldProjectExpiryAndReportExpiredGivenExpiryDatePassed()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieWorkforceSchema.Statements, ct: TestContext.Current.CancellationToken);
        await using var identities = new CassieServiceIdentityDirectory(database.Database);
        await using var roster = new CassieWorkforceObservationDirectory(database.Database);
        var tenantId = Uuid.CreateVersion4();
        var ownerId = Uuid.CreateVersion4();
        await ApplyRosterAsync(roster, tenantId, Relationship(tenantId, ownerId, "E-1", "active"));
        var expiring = Recorded(tenantId, "a-expiring", ownerId, Today.AddMonths(6));
        expiring = expiring with { Terms = expiring.Terms with { ExpiresOn = Today.AddMonths(1) } };
        var lasting = Recorded(tenantId, "b-lasting", ownerId, Today.AddMonths(6));
        await ApplyAsync(identities, tenantId, expiring, lasting);
        var handler = Handler(identities, roster, new FixedClock(Now.AddMonths(2)));

        // Act
        var page = await handler.HandleAsync(Context(tenantId, null), CancellationToken.None);

        // Assert
        Assert.Equal(Today.AddMonths(1), page.Value.Items[0].ExpiresOn);
        Assert.Equal([true, false], page.Value.Items.Select(item => item.Expired));
        Assert.Null(page.Value.Items[1].ExpiresOn);
    }

    static ListServiceIdentitiesHandler Handler(CassieServiceIdentityDirectory identities,
        CassieWorkforceObservationDirectory roster, TimeProvider clock)
    {
        var events = new InMemoryEventStore();
        return new ListServiceIdentitiesHandler(identities,
            new ServiceIdentityReadConsistency(identities, new NoSource(), events),
            new ServiceIdentityOwnership(roster, new NoSource(),
                new WorkforceObservationReadConsistency(roster, events), clock));
    }

    static RequestContext<ListServiceIdentities> Context(Uuid tenantId, bool? unownedOnly) =>
        new(new ListServiceIdentities(tenantId, unownedOnly), Actor());

    static ServiceIdentityRecorded Recorded(Uuid tenantId, string name, Uuid ownerId,
        DateOnly reviewBy) =>
        new(tenantId, Uuid.CreateVersion4(), new ServiceIdentityTerms(name, "workload",
            "Nightly export", null, "active", "person", ownerId, reviewBy), Author, Now);

    static WorkRelationshipRecorded Relationship(Uuid tenantId, Uuid personId, string workerId,
        string status) =>
        new(tenantId, WorkRelationship.IdFor(tenantId, workerId), personId, workerId,
            new WorkRelationshipTerms("employee", status, new DateOnly(2025, 1, 6),
                status == "ended" ? new DateOnly(2026, 9, 1) : null, null, null, null), Author, Now);

    static async ValueTask ApplyAsync(CassieServiceIdentityDirectory directory, Uuid tenantId,
        params DomainEvent[] events)
    {
        await using var batch = await directory.BeginAsync(new ProjectionBatchContext(
            new CheckpointIdentity("ServiceIdentityDirectoryV1",
                EventStreamPattern.ForPattern(tenantId.ToString(), "service-identities")),
            ProjectionCheckpoint.Start));
        foreach (var domainEvent in events)
            await directory.ApplyAsync(domainEvent);
        await batch.CommitAsync(ProjectionCheckpoint.Start);
    }

    static async ValueTask ApplyRosterAsync(CassieWorkforceObservationDirectory directory,
        Uuid tenantId, params DomainEvent[] events)
    {
        await using var batch = await directory.BeginAsync(new ProjectionBatchContext(
            new CheckpointIdentity("WorkforceObservationsV1",
                EventStreamPattern.ForPattern(tenantId.ToString(), "work-relationships")),
            ProjectionCheckpoint.Start));
        foreach (var domainEvent in events)
            await directory.ApplyAsync(domainEvent);
        await batch.CommitAsync(ProjectionCheckpoint.Start);
    }

    sealed class NoSource : IAggregateReader
    {
        public ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate,
            CancellationToken ct = default) where TAggregate : Aggregate => ValueTask.FromResult(aggregate);
    }

    sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    static ClaimsPrincipal Actor() => new(new ClaimsIdentity(
        [new Claim("iss", "bdgrz"), new Claim("sub", Uuid.CreateVersion4().ToString())], "BdgrzSession"));
}
