using Badger.Features.AccessControl.Projections;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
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
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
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
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Exports.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.AccessControl.Tests;

[Trait("Category", "CassieIntegration")]
public sealed class CassieTeamMemberDirectoryReaderTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid TeamId = Uuid.CreateVersion4();

    [Fact]
    public async Task ShouldReturnEveryMemberGivenTeamQuery()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        var first = Uuid.CreateVersion4();
        var second = Uuid.CreateVersion4();
        await SeedAsync(database.Database, TeamId, first);
        await SeedAsync(database.Database, TeamId, second);
        await using var reader = new CassieTeamMemberDirectoryReader(database.Database, new InMemoryEventStore());

        // Act
        var page = await reader.ListAsync(
            TenantId, TeamId, null, null, null, descending: false, CancellationToken.None);

        // Assert
        Assert.Equal(2, page.Items.Length);
        Assert.Null(page.NextCursor);
    }

    [Fact]
    public async Task ShouldFindMemberRemovalAfterCheckpointGivenLaggingTeamProjection()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        var events = new InMemoryEventStore();
        var memberId = Uuid.CreateVersion4();
        await using var reader = new CassieTeamMemberDirectoryReader(database.Database, events);
        var pattern = EventStreamPattern.ForPattern(TenantId.ToString());
        var identity = new CheckpointIdentity("TeamMemberDirectory", pattern);
        await using (var batch = await reader.BeginAsync(new ProjectionBatchContext(
                         identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await reader.ApplyAsync(TeamMemberFacts.Assigned(TenantId, TeamId, memberId), TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        var assignmentId = RbacIds.TeamMember(TenantId, TeamId, memberId);
        DomainEvent removed = TeamMemberFacts.Removed(TenantId, TeamId, memberId, Uuid.Empty, Uuid.CreateVersion4());
        removed.AttachMetadata(new DomainEventMetadata(Uuid.CreateVersion4(), assignmentId, 1,
            DateTimeOffset.UtcNow));
        await events.AppendAsync(new EventStreamAddress(TenantId.ToString(), "rbac-team-members",
            assignmentId.ToString()), 0, [removed], TestContext.Current.CancellationToken);

        // Act
        var pendingRemoval = await reader.HasPendingRemovalAsync(TenantId, TeamId, memberId, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(pendingRemoval);
    }

    [Fact]
    public async Task ShouldReturnCurrentAssignmentsGivenProjectionAndEventTail()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        var events = new InMemoryEventStore();
        var memberId = Uuid.CreateVersion4();
        var nextTeamId = Uuid.CreateVersion4();
        await using var reader = new CassieTeamMemberDirectoryReader(database.Database, events);
        var pattern = EventStreamPattern.ForPattern(TenantId.ToString());
        var identity = new CheckpointIdentity("TeamMemberDirectory", pattern);
        await using (var batch = await reader.BeginAsync(new ProjectionBatchContext(
                         identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await reader.ApplyAsync(TeamMemberFacts.Assigned(TenantId, TeamId, memberId), TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        var removed = TeamMemberFacts.Removed(TenantId, TeamId, memberId, Uuid.Empty, Uuid.CreateVersion4());
        removed.AttachMetadata(new DomainEventMetadata(Uuid.CreateVersion4(),
            RbacIds.TeamMember(TenantId, TeamId, memberId), 1, DateTimeOffset.UtcNow));
        var assigned = TeamMemberFacts.Assigned(TenantId, nextTeamId, memberId);
        assigned.AttachMetadata(new DomainEventMetadata(Uuid.CreateVersion4(),
            RbacIds.TeamMember(TenantId, nextTeamId, memberId), 1, DateTimeOffset.UtcNow));
        await events.AppendAsync(new EventStreamAddress(TenantId.ToString(), "rbac-team-members",
            RbacIds.TeamMember(TenantId, TeamId, memberId).ToString()), 0, [removed], TestContext.Current.CancellationToken);
        await events.AppendAsync(new EventStreamAddress(TenantId.ToString(), "rbac-team-members",
            RbacIds.TeamMember(TenantId, nextTeamId, memberId).ToString()), 0, [assigned], TestContext.Current.CancellationToken);

        // Act
        var assignments = await reader.ListMemberAssignmentsAsync(TenantId, memberId, TestContext.Current.CancellationToken);

        // Assert
        var assignment = Assert.Single(assignments);
        Assert.Equal(nextTeamId, assignment.TeamId);
    }

    [Fact]
    public async Task ShouldHonorLaterAssignmentGivenRemovalAndReassignmentBeforeProjectionCatchesUp()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        var events = new InMemoryEventStore();
        var memberId = Uuid.CreateVersion4();
        await using var reader = new CassieTeamMemberDirectoryReader(database.Database, events);
        var pattern = EventStreamPattern.ForPattern(TenantId.ToString());
        var identity = new CheckpointIdentity("TeamMemberDirectory", pattern);
        await using (var batch = await reader.BeginAsync(new ProjectionBatchContext(
                         identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await reader.ApplyAsync(TeamMemberFacts.Assigned(TenantId, TeamId, memberId), TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        var assignmentId = RbacIds.TeamMember(TenantId, TeamId, memberId);
        var address = new EventStreamAddress(TenantId.ToString(), "rbac-team-members",
            assignmentId.ToString());
        DomainEvent removed = TeamMemberFacts.Removed(TenantId, TeamId, memberId, Uuid.Empty, Uuid.CreateVersion4());
        removed.AttachMetadata(new DomainEventMetadata(Uuid.CreateVersion4(), assignmentId, 1,
            DateTimeOffset.UtcNow));
        DomainEvent reassigned = TeamMemberFacts.Assigned(TenantId, TeamId, memberId);
        reassigned.AttachMetadata(new DomainEventMetadata(Uuid.CreateVersion4(), assignmentId, 2,
            DateTimeOffset.UtcNow.AddSeconds(1)));
        await events.AppendAsync(address, 0, [removed, reassigned], TestContext.Current.CancellationToken);

        // Act
        var pendingRemoval = await reader.HasPendingRemovalAsync(TenantId, TeamId, memberId, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(pendingRemoval);
    }

    [Fact]
    public async Task ShouldReturnMembersOnlyGivenRequestedTeam()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        var otherTeamId = Uuid.CreateVersion4();
        var member = Uuid.CreateVersion4();
        var otherMember = Uuid.CreateVersion4();
        await SeedAsync(database.Database, TeamId, member);
        await SeedAsync(database.Database, otherTeamId, otherMember);
        await using var reader = new CassieTeamMemberDirectoryReader(database.Database, new InMemoryEventStore());

        // Act
        var page = await reader.ListAsync(
            TenantId, TeamId, null, null, null, descending: false, CancellationToken.None);

        // Assert
        var result = Assert.Single(page.Items);
        Assert.Equal(member, result.MemberId);
    }

    [Fact]
    public async Task ShouldAvoidEmptyPageGivenReturnedCursor()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        await SeedAsync(database.Database, TeamId, Uuid.CreateVersion4());
        await SeedAsync(database.Database, TeamId, Uuid.CreateVersion4());
        await using var reader = new CassieTeamMemberDirectoryReader(database.Database, new InMemoryEventStore());

        // Act
        var firstPage = await reader.ListAsync(
            TenantId, TeamId, 1, null, null, descending: false, CancellationToken.None);

        // Assert
        Assert.Single(firstPage.Items);
        Assert.NotNull(firstPage.NextCursor);

        var secondPage = await reader.ListAsync(
            TenantId, TeamId, 1, firstPage.NextCursor, null, descending: false, CancellationToken.None);

        Assert.Single(secondPage.Items);
        Assert.Null(secondPage.NextCursor);
    }

    // Regression test: Search must match a substring anywhere in the member ID, not just a prefix —
    // the KvDirectory 1.3.0 migration briefly narrowed this to prefix-only before being caught and
    // fixed.
    [Fact]
    public async Task ShouldFilterMembersGivenIdSubstring()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        var member = Uuid.CreateVersion4();
        var otherMember = Uuid.CreateVersion4();
        await SeedAsync(database.Database, TeamId, member);
        await SeedAsync(database.Database, TeamId, otherMember);
        await using var reader = new CassieTeamMemberDirectoryReader(database.Database, new InMemoryEventStore());
        var middleOfMemberId = member.ToString().Substring(9, 8);

        // Act
        var page = await reader.ListAsync(
            TenantId, TeamId, null, null, middleOfMemberId, descending: false, CancellationToken.None);

        // Assert
        var result = Assert.Single(page.Items);
        Assert.Equal(member, result.MemberId);
    }

    static async Task SeedAsync(CassieProjectionDatabase database, Uuid teamId, Uuid memberId)
    {
        await using var repository = new CassieTeamMemberDirectoryReader(database, new InMemoryEventStore());
        var identity = new CheckpointIdentity("TeamMemberDirectory", EventStreamPattern.ForPattern(TenantId.ToString()));
        await using var batch = await repository.BeginAsync(new ProjectionBatchContext(identity, ProjectionCheckpoint.Start));
        await repository.ApplyAsync(TeamMemberFacts.Assigned(TenantId, teamId, memberId));
        await batch.CommitAsync(ProjectionCheckpoint.Start);
    }
}
