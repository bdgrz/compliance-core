using Badger.Features.Workforce.Projections;
using Badger.Tests.Testing;
using System.Security.Claims;
using Cntryl.Fitz.Extensions;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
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
public sealed class CassieWorkRelationshipDirectoryTests
{
    static readonly DateTimeOffset Now = new(2026, 9, 30, 12, 0, 0, TimeSpan.Zero);
    static readonly ActorReference Author = ActorReference.ForMember(Uuid.CreateVersion4(), "Author");

    [Fact]
    public async Task ShouldOrderByWorkerIdAndKeepTenantsSeparateGivenSharedProjection()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieWorkforceSchema.Statements, ct: TestContext.Current.CancellationToken);
        await using var directory = new CassieWorkRelationshipDirectory(database.Database);
        var tenantId = Uuid.CreateVersion4();
        await ApplyAsync(directory, tenantId, Recorded(tenantId, "E-200"), Recorded(tenantId, "E-100"));

        // Act
        var page = await directory.ListAsync(tenantId, 50, null, TestContext.Current.CancellationToken);
        var alien = await directory.ListAsync(Uuid.CreateVersion4(), 50, null, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(["E-100", "E-200"], page.Items.Select(item => item.SourceWorkerId));
        Assert.All(page.Items, item => Assert.Equal("manual", item.SourceKind));
        Assert.Empty(alien.Items);
    }

    [Fact]
    public async Task ShouldApplyLeaverRevisionAndRejectOutOfOrderGivenRecordedRelationship()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieWorkforceSchema.Statements, ct: TestContext.Current.CancellationToken);
        await using var directory = new CassieWorkRelationshipDirectory(database.Database);
        var tenantId = Uuid.CreateVersion4();
        var recorded = Recorded(tenantId, "E-100");
        var ended = recorded.Terms with { LifecycleStatus = "ended", EndDate = new DateOnly(2026, 9, 1) };
        await ApplyAsync(directory, tenantId, recorded,
            new WorkRelationshipRevised(tenantId, recorded.RelationshipId, 2, ended, Author, Now));

        // Act
        var view = await directory.GetAsync(tenantId, recorded.RelationshipId, TestContext.Current.CancellationToken);
        var outOfOrder = await Record.ExceptionAsync(() => ApplyAsync(directory, tenantId,
            new WorkRelationshipRevised(tenantId, recorded.RelationshipId, 4, ended, Author, Now)).AsTask());

        // Assert
        Assert.Equal(2, view!.Revision);
        Assert.Equal("ended", view.LifecycleStatus);
        Assert.Equal(new DateOnly(2026, 9, 1), view.EndDate);
        Assert.IsType<InvalidOperationException>(outOfOrder);
    }

    [Fact]
    public async Task ShouldRedactManagerGivenListButNotGivenSingleRead()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieWorkforceSchema.Statements, ct: TestContext.Current.CancellationToken);
        await using var directory = new CassieWorkRelationshipDirectory(database.Database);
        var tenantId = Uuid.CreateVersion4();
        var recorded = Recorded(tenantId, "E-100");
        await ApplyAsync(directory, tenantId, recorded);
        await using var roster = new CassieWorkforceObservationDirectory(database.Database);
        var handler = new ListWorkRelationshipsHandler(directory,
            new WorkRelationshipReadConsistency(directory, new NoSource(), new InMemoryEventStore()),
            new WorkRelationshipSponsorship(roster, new WorkforceObservationReadConsistency(roster, new InMemoryEventStore())));
        var context = new RequestContext<ListWorkRelationships>(new ListWorkRelationships(tenantId), Actor());

        // Act
        var listed = await handler.HandleAsync(context, CancellationToken.None);
        var single = await directory.GetAsync(tenantId, recorded.RelationshipId, TestContext.Current.CancellationToken);

        // Assert
        var item = Assert.Single(listed.Value.Items);
        Assert.Null(item.ManagerPersonId);
        Assert.True(item.RestrictedFieldsRedacted);
        Assert.Equal(recorded.Terms.ManagerPersonId, single!.ManagerPersonId);
        Assert.False(single.RestrictedFieldsRedacted);
    }

    static WorkRelationshipRecorded Recorded(Uuid tenantId, string workerId) =>
        new(tenantId, WorkRelationship.IdFor(tenantId, workerId), Uuid.CreateVersion4(), workerId,
            new WorkRelationshipTerms("employee", "active", new DateOnly(2025, 1, 6), null,
                "Engineering", Uuid.CreateVersion4(), null), Author, Now);

    static async ValueTask ApplyAsync(CassieWorkRelationshipDirectory directory, Uuid tenantId,
        params DomainEvent[] events)
    {
        await using var batch = await directory.BeginAsync(new ProjectionBatchContext(
            new CheckpointIdentity("WorkRelationshipDirectoryV1",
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

    static ClaimsPrincipal Actor() => new(new ClaimsIdentity(
        [new Claim("iss", "bdgrz"), new Claim("sub", Uuid.CreateVersion4().ToString())], "BdgrzSession"));
}
