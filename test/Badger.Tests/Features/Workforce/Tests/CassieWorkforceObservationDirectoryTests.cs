using Badger.Features.Workforce.Projections;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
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
using Badger.Features.Workforce.Models;
namespace Badger.Tests.Features.Workforce.Tests;

[Collection("Cassie test server")]
[Trait("Category", "CassieIntegration")]
public sealed class CassieWorkforceObservationDirectoryTests
{
    static readonly DateTimeOffset Now = new(2026, 9, 30, 12, 0, 0, TimeSpan.Zero);
    static readonly ActorReference Author = ActorReference.ForMember(Uuid.CreateVersion4(), "Author");
    static readonly DateOnly Start = new(2025, 1, 6);

    [Fact]
    public async Task ShouldObserveJoinerMoverAndLeaverGivenRosterRevisions()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieWorkforceSchema.Statements, ct: TestContext.Current.CancellationToken);
        await using var directory = new CassieWorkforceObservationDirectory(database.Database);
        var tenantId = Uuid.CreateVersion4();
        var recorded = Recorded(tenantId, "E-100");
        var moved = recorded.Terms with { Department = "Finance" };
        var managerOnly = moved with { ManagerPersonId = Uuid.CreateVersion4() };
        var ended = managerOnly with { LifecycleStatus = "ended", EndDate = new DateOnly(2026, 9, 1) };
        var rehired = ended with { LifecycleStatus = "active", EndDate = null };

        // Act
        await ApplyAsync(directory, tenantId, recorded,
            Revised(recorded, 2, moved, 1), Revised(recorded, 3, managerOnly, 2),
            Revised(recorded, 4, ended, 3), Revised(recorded, 5, rehired, 4));
        var all = await directory.ListAsync(tenantId, null, 50, null, TestContext.Current.CancellationToken);
        var leavers = await directory.ListAsync(tenantId, "leaver", 50, null, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(["joiner", "mover", "leaver", "joiner"], all.Items.Select(item => item.Kind));
        Assert.Equal([1L, 2L, 4L, 5L], all.Items.Select(item => item.RelationshipRevision));
        Assert.Equal(["department"], all.Items[1].ChangedFields);
        Assert.All(all.Items, item => Assert.Equal("open", item.Status));
        var leaver = Assert.Single(leavers.Items);
        Assert.Equal(new DateOnly(2026, 9, 1), leaver.EffectiveDate);
        Assert.Equal(recorded.PersonId, leaver.PersonId);
    }

    [Fact]
    public async Task ShouldReportOwnerStatusesAndKeepTenantsSeparateGivenSharedProjection()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieWorkforceSchema.Statements, ct: TestContext.Current.CancellationToken);
        await using var directory = new CassieWorkforceObservationDirectory(database.Database);
        var tenantId = Uuid.CreateVersion4();
        var recorded = Recorded(tenantId, "E-100");
        var ended = recorded.Terms with { LifecycleStatus = "ended", EndDate = new DateOnly(2026, 9, 1) };
        await ApplyAsync(directory, tenantId, recorded, Revised(recorded, 2, ended, 1));

        // Act
        var statuses = await directory.ListRelationshipStatusesAsync(tenantId, recorded.PersonId, TestContext.Current.CancellationToken);
        var alien = await directory.ListAsync(Uuid.CreateVersion4(), null, 50, null, TestContext.Current.CancellationToken);
        var alienStatuses = await directory.ListRelationshipStatusesAsync(Uuid.CreateVersion4(),
            recorded.PersonId, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(["ended"], statuses);
        Assert.Empty(alien.Items);
        Assert.Empty(alienStatuses);
    }

    static WorkRelationshipRecorded Recorded(Uuid tenantId, string workerId) =>
        new(tenantId, WorkRelationship.IdFor(tenantId, workerId), Uuid.CreateVersion4(), workerId,
            new WorkRelationshipTerms("employee", "active", Start, null, "Engineering",
                Uuid.CreateVersion4(), null), Author, Now);

    static WorkRelationshipRevised Revised(WorkRelationshipRecorded recorded, long revision,
        WorkRelationshipTerms terms, int minutes) =>
        new(recorded.TenantId, recorded.RelationshipId, revision, terms, Author,
            Now.AddMinutes(minutes));

    static async ValueTask ApplyAsync(CassieWorkforceObservationDirectory directory, Uuid tenantId,
        params DomainEvent[] events)
    {
        await using var batch = await directory.BeginAsync(new ProjectionBatchContext(
            new CheckpointIdentity("WorkforceObservationsV1",
                EventStreamPattern.ForPattern(tenantId.ToString(), "work-relationships")),
            ProjectionCheckpoint.Start));
        foreach (var domainEvent in events)
            await directory.ApplyAsync(domainEvent);
        await batch.CommitAsync(ProjectionCheckpoint.Start);
    }
}
