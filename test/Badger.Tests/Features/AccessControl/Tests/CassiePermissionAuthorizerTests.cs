using System.Text.Json;
using Badger.Features.AccessControl.Readers;
using System.Runtime.CompilerServices;
using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Projections;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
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
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Events;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Programs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Readers;
using Badger.Tests;
namespace Badger.Tests.Features.AccessControl.Tests;

[Trait("Category", "CassieIntegration")]
public sealed class CassiePermissionAuthorizerTests
{
    [Fact]
    public async Task ShouldDenyGraphExplanationAndPermissionGivenForeignStoredGraphTenant()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        var tenant = Uuid.CreateVersion4();
        var user = Uuid.CreateVersion4();
        var member = RbacIds.Member(tenant, user);
        await using var permissions = new CassiePermissionAuthorizer(database.Database,
            new FixedMembershipDirectory(true), new InMemoryEventStore(), new FixedMemberAccessEligibility(true));
        await SeedActiveTeamGrantAsync(permissions, tenant, user, BuiltInRbac.AdministratorsTeamId(tenant),
            BuiltInRbac.TenantAdministrationRoleId(tenant));
        Assert.True(await permissions.IsAllowedAsync(tenant, user, member, RbacPermissions.TenantAccess, TestContext.Current.CancellationToken));
        await ReplaceStoredGraphTenantAsync(database);

        // Act
        var explanation = await permissions.ReadAsync(tenant, member, TestContext.Current.CancellationToken);
        var allowed = await permissions.IsAllowedAsync(tenant, user, member, RbacPermissions.TenantAccess, TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(explanation);
        Assert.False(allowed);
        await using var connection = await database.DataSource.OpenConnectionAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT member_id FROM access_permission_grants";
        Assert.Equal(member.ToString(), await command.ExecuteScalarAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldPreserveRowsAndCheckpointGivenForeignStoredGraphTenantDuringApply()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        var tenant = Uuid.CreateVersion4();
        var user = Uuid.CreateVersion4();
        var member = RbacIds.Member(tenant, user);
        await using var permissions = new CassiePermissionAuthorizer(database.Database,
            new FixedMembershipDirectory(true), new InMemoryEventStore(), new FixedMemberAccessEligibility(true));
        await SeedActiveTeamGrantAsync(permissions, tenant, user, BuiltInRbac.AdministratorsTeamId(tenant),
            BuiltInRbac.TenantAdministrationRoleId(tenant));
        var identity = new CheckpointIdentity("PermissionProjection", EventStreamPattern.ForPattern(tenant.ToString()));
        var originalCheckpoint = new ProjectionCheckpoint(new EventCursor("stored-graph-before-refusal"));
        await using (var batch = await permissions.BeginAsync(new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
            await batch.CommitAsync(originalCheckpoint, TestContext.Current.CancellationToken);
        var corruptedPayload = await ReplaceStoredGraphTenantAsync(database);

        // Act
        Exception? failure;
        await using (await permissions.BeginAsync(new ProjectionBatchContext(identity, originalCheckpoint), TestContext.Current.CancellationToken))
            failure = await Record.ExceptionAsync(async () =>
                await permissions.ApplyAsync(RbacFacts.TeamDefinedFact(tenant, Uuid.CreateVersion4(), "Another team"), TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<InvalidOperationException>(failure);
        Assert.Equal(originalCheckpoint, await permissions.LoadCheckpointAsync(identity, TestContext.Current.CancellationToken));
        await using var connection = await database.DataSource.OpenConnectionAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT payload FROM access_permission_states";
        Assert.Equal(corruptedPayload, await command.ExecuteScalarAsync(cancellationToken: TestContext.Current.CancellationToken));
        command.CommandText = "SELECT member_id FROM access_permission_grants";
        Assert.Equal(member.ToString(), await command.ExecuteScalarAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    static async Task<string> ReplaceStoredGraphTenantAsync(CassieRepositoryTestDatabase database)
    {
        await using var connection = await database.DataSource.OpenConnectionAsync(TestContext.Current.CancellationToken);
        string projection;
        string payload;
        await using (var read = connection.CreateCommand())
        {
            read.CommandText = "SELECT projection_key, payload FROM access_permission_states";
            await using var rows = await read.ExecuteReaderAsync(TestContext.Current.CancellationToken);
            Assert.True(await rows.ReadAsync(TestContext.Current.CancellationToken));
            projection = rows.GetString(0);
            var state = JsonSerializer.Deserialize(rows.GetString(1), ComplianceCoreJsonContext.Default.PermissionProjectionState)!;
            state.TenantId = Uuid.CreateVersion4();
            payload = JsonSerializer.Serialize(state, ComplianceCoreJsonContext.Default.PermissionProjectionState);
            Assert.False(await rows.ReadAsync(TestContext.Current.CancellationToken));
        }
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM access_permission_states WHERE projection_key = @scope";
        var scopeParameter = command.CreateParameter();
        scopeParameter.ParameterName = "scope";
        scopeParameter.Value = projection;
        _ = command.Parameters.Add(scopeParameter);
        Assert.Equal(1, await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));
        command.CommandText = "INSERT INTO access_permission_states (projection_key, payload) VALUES (@scope, @payload)";
        var payloadParameter = command.CreateParameter();
        payloadParameter.ParameterName = "payload";
        payloadParameter.Value = payload;
        _ = command.Parameters.Add(payloadParameter);
        Assert.Equal(1, await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));
        return payload;
    }

    [Fact]
    public async Task ShouldDenyGivenRevocationProjectsBetweenExplanationAndPendingScan()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var memberId = RbacIds.Member(tenantId, userId);
        var teamId = BuiltInRbac.AdministratorsTeamId(tenantId);
        var roleId = BuiltInRbac.TenantAdministrationRoleId(tenantId);
        CassiePermissionAuthorizer? permissions = null;
        var events = new ProjectionInterleavingReader(async () =>
        {
            var identity = new CheckpointIdentity("PermissionProjection",
                EventStreamPattern.ForPattern(tenantId.ToString()));
            await using var batch = await permissions!.BeginAsync(new ProjectionBatchContext(
                identity, ProjectionCheckpoint.Start));
            await permissions.ApplyAsync(TeamMemberFacts.Removed(tenantId, teamId, memberId, Uuid.Empty, Uuid.CreateVersion4()));
            await batch.CommitAsync(ProjectionCheckpoint.Start);
        });
        permissions = new CassiePermissionAuthorizer(database.Database, new FixedMembershipDirectory(true), events,
            new FixedMemberAccessEligibility(true));
        await SeedActiveTeamGrantAsync(permissions, tenantId, userId, teamId, roleId);

        // Act: the read of explained access sees the old team grant, then the projector
        // removes its key just before the pending-event iterator is read.
        var allowed = await permissions.IsAllowedAsync(tenantId, userId, memberId,
            RbacPermissions.TenantAccess, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(events.Interleaved);
        Assert.False(allowed);
    }

    [Fact]
    public async Task ShouldDenyGivenSuspensionCommitsAfterPendingScanBeforeFinalGrantRead()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        var sourceEvents = new InMemoryEventStore();
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(sourceEvents);
        services.AddPortia();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var writer = scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var memberId = RbacIds.Member(tenantId, userId);
        var teamId = BuiltInRbac.AdministratorsTeamId(tenantId);
        var roleId = BuiltInRbac.TenantAdministrationRoleId(tenantId);
        var member = new Member(tenantId, userId);
        Assert.True(member.Register().IsSuccess);
        await writer.SaveAsync(member, new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);
        var projectedMembership = new FixedMembershipDirectory(true);
        var events = new SuspensionAfterScanReader(sourceEvents, async () =>
        {
            var current = await reader.HydrateAsync(new Member(tenantId, userId), TestContext.Current.CancellationToken);
            Assert.True(current.Suspend(RbacIds.Member(tenantId, Uuid.CreateVersion4()),
                "Administrator", DateTimeOffset.UtcNow, "Access review.").IsSuccess);
            await writer.SaveAsync(current, new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);
        });
        var permissions = new CassiePermissionAuthorizer(database.Database, projectedMembership, events,
            new EventSourcedMemberAccessEligibility(reader));
        await SeedActiveTeamGrantAsync(permissions, tenantId, userId, teamId, roleId);

        // Act: the scan has no suspension to return; it commits as that scan finishes,
        // before the materialized grant key is re-read.
        var allowed = await permissions.IsAllowedAsync(tenantId, userId, memberId,
            RbacPermissions.TenantAccess, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(events.Interleaved);
        Assert.True((await reader.HydrateAsync(new Member(tenantId, userId), TestContext.Current.CancellationToken)).IsSuspended);
        Assert.True(await projectedMembership.IsMemberAsync(tenantId.ToString(), userId, TestContext.Current.CancellationToken));
        Assert.NotEmpty(await permissions.ReadAsync(tenantId, memberId, TestContext.Current.CancellationToken));
        Assert.False(allowed);
    }

    [Fact]
    public async Task ShouldDenyGivenLegacyGrantKeyWithoutExplanationAndPendingSuspension()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        var events = new InMemoryEventStore();
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var memberId = RbacIds.Member(tenantId, userId);
        var permissions = new CassiePermissionAuthorizer(database.Database, new FixedMembershipDirectory(true), events,
            new FixedMemberAccessEligibility(true));
        await SeedActiveTeamGrantAsync(permissions, tenantId, userId,
            BuiltInRbac.AdministratorsTeamId(tenantId), BuiltInRbac.TenantAdministrationRoleId(tenantId));
        await using (var connection = await database.DataSource.OpenConnectionAsync(TestContext.Current.CancellationToken))
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "DELETE FROM access_permission_states";
            Assert.Equal(1, await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));
        }
        Assert.Empty(await permissions.ReadAsync(tenantId, memberId, TestContext.Current.CancellationToken));
        Assert.False(await permissions.IsAllowedAsync(tenantId, userId, memberId,
            RbacPermissions.TenantAccess, TestContext.Current.CancellationToken));
        DomainEvent suspension = MemberFacts.Suspended(tenantId, memberId, userId, Uuid.CreateVersion4(),
            "Alex Admin", DateTimeOffset.UtcNow, "Employment ended.");
        suspension.AttachMetadata(new DomainEventMetadata(Uuid.CreateVersion4(), memberId, 1,
            DateTimeOffset.UtcNow));
        await events.AppendAsync(new EventStreamAddress(tenantId.ToString(), "rbac-members",
            memberId.ToString()), 0, [suspension], TestContext.Current.CancellationToken);

        // Act
        var allowed = await permissions.IsAllowedAsync(tenantId, userId, memberId,
            RbacPermissions.TenantAccess, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(allowed);
    }

    [Fact]
    public async Task ShouldDenyGivenMemberSuspensionHasNotReachedPermissionProjection()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        var events = new InMemoryEventStore();
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var memberId = RbacIds.Member(tenantId, userId);
        var teamId = BuiltInRbac.AdministratorsTeamId(tenantId);
        var roleId = BuiltInRbac.TenantAdministrationRoleId(tenantId);
        var membership = new FixedMembershipDirectory(true);
        using var services = CreateServices(database.Database, membership, events);
        var permissions = ActivatorUtilities.CreateInstance<CassiePermissionAuthorizer>(services);
        var pattern = EventStreamPattern.ForPattern(tenantId.ToString());
        var identity = new CheckpointIdentity("PermissionProjection", pattern);
        await SeedActiveTeamGrantAsync(permissions, tenantId, userId, teamId, roleId);
        Assert.True(await permissions.IsAllowedAsync(tenantId, userId, memberId,
            RbacPermissions.TenantAccess, TestContext.Current.CancellationToken));
        DomainEvent suspension = MemberFacts.Suspended(tenantId, memberId, userId, Uuid.CreateVersion4(),
            "Alex Admin", DateTimeOffset.UtcNow, "Employment ended.");
        suspension.AttachMetadata(new DomainEventMetadata(Uuid.CreateVersion4(), memberId, 1,
            DateTimeOffset.UtcNow));
        var stream = new EventStreamAddress(tenantId.ToString(), "rbac-members", memberId.ToString());
        await events.AppendAsync(stream, 0, [suspension], TestContext.Current.CancellationToken);

        // Act
        var allowedWhileProjectionLags = await permissions.IsAllowedAsync(tenantId, userId,
            memberId, RbacPermissions.TenantAccess, TestContext.Current.CancellationToken);
        var cursor = EventCursor.Start;
        await foreach (var record in events.ReadAsync(pattern, cursor, CancellationToken.None))
        {
            await using var batch = await permissions.BeginAsync(new ProjectionBatchContext(
                identity, new ProjectionCheckpoint(cursor)), TestContext.Current.CancellationToken);
            await permissions.ApplyAsync(record.Event, TestContext.Current.CancellationToken);
            cursor = record.NextCursor;
            await batch.CommitAsync(new ProjectionCheckpoint(cursor), TestContext.Current.CancellationToken);
        }
        var deniedAfterProjection = await permissions.IsAllowedAsync(tenantId, userId,
            memberId, RbacPermissions.TenantAccess, TestContext.Current.CancellationToken);

        DomainEvent reinstatement = MemberFacts.Reinstated(tenantId, memberId, userId,
            "client_personnel",
            Uuid.CreateVersion4(), "Alex Admin", DateTimeOffset.UtcNow);
        reinstatement.AttachMetadata(new DomainEventMetadata(Uuid.CreateVersion4(), memberId, 2,
            DateTimeOffset.UtcNow));
        await events.AppendAsync(stream, 1, [reinstatement], TestContext.Current.CancellationToken);
        var deniedWhileReinstatementLags = await permissions.IsAllowedAsync(tenantId, userId,
            memberId, RbacPermissions.TenantAccess, TestContext.Current.CancellationToken);
        var restartedPermissions = new CassiePermissionAuthorizer(database.Database, membership, events,
            new FixedMemberAccessEligibility(true));
        await foreach (var record in events.ReadAsync(pattern, cursor, CancellationToken.None))
        {
            await using var batch = await restartedPermissions.BeginAsync(new ProjectionBatchContext(
                identity, new ProjectionCheckpoint(cursor)), TestContext.Current.CancellationToken);
            await restartedPermissions.ApplyAsync(record.Event, TestContext.Current.CancellationToken);
            cursor = record.NextCursor;
            await batch.CommitAsync(new ProjectionCheckpoint(cursor), TestContext.Current.CancellationToken);
        }
        var allowedAfterRecovery = await restartedPermissions.IsAllowedAsync(tenantId, userId,
            memberId, RbacPermissions.TenantAccess, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(allowedWhileProjectionLags);
        Assert.False(deniedAfterProjection);
        Assert.False(deniedWhileReinstatementLags);
        Assert.True(allowedAfterRecovery);
    }

    [Fact]
    public async Task ShouldDenyGivenTeamMemberRemovalHasNotReachedPermissionProjection()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        var events = new InMemoryEventStore();
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var memberId = RbacIds.Member(tenantId, userId);
        var teamId = BuiltInRbac.AdministratorsTeamId(tenantId);
        var roleId = BuiltInRbac.TenantAdministrationRoleId(tenantId);
        var membership = new FixedMembershipDirectory(true);
        using var services = CreateServices(database.Database, membership, events);
        var permissions = ActivatorUtilities.CreateInstance<CassiePermissionAuthorizer>(services);
        var pattern = EventStreamPattern.ForPattern(tenantId.ToString());
        var identity = new CheckpointIdentity("PermissionProjection", pattern);
        await SeedActiveTeamGrantAsync(permissions, tenantId, userId, teamId, roleId);
        var assignmentId = RbacIds.TeamMember(tenantId, teamId, memberId);
        DomainEvent assigned = TeamMemberFacts.Assigned(tenantId, teamId, memberId);
        assigned.AttachMetadata(new DomainEventMetadata(Uuid.CreateVersion4(), assignmentId, 1,
            DateTimeOffset.UtcNow));
        DomainEvent removal = TeamMemberFacts.Removed(tenantId, teamId, memberId, Uuid.Empty, Uuid.CreateVersion4());
        removal.AttachMetadata(new DomainEventMetadata(Uuid.CreateVersion4(), assignmentId, 2,
            DateTimeOffset.UtcNow));
        await events.AppendAsync(new EventStreamAddress(tenantId.ToString(), "rbac-team-members",
            assignmentId.ToString()), 0, [assigned, removal], TestContext.Current.CancellationToken);

        // Act
        var allowedWhileProjectionLags = await permissions.IsAllowedAsync(tenantId, userId,
            memberId, RbacPermissions.TenantAccess, TestContext.Current.CancellationToken);
        var cursor = EventCursor.Start;
        await foreach (var record in events.ReadAsync(pattern, cursor, CancellationToken.None))
        {
            await using var batch = await permissions.BeginAsync(new ProjectionBatchContext(
                identity, new ProjectionCheckpoint(cursor)), TestContext.Current.CancellationToken);
            await permissions.ApplyAsync(record.Event, TestContext.Current.CancellationToken);
            cursor = record.NextCursor;
            await batch.CommitAsync(new ProjectionCheckpoint(cursor), TestContext.Current.CancellationToken);
        }
        var allowedAfterProjectionRecovers = await permissions.IsAllowedAsync(tenantId, userId,
            memberId, RbacPermissions.TenantAccess, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(allowedWhileProjectionLags);
        Assert.False(allowedAfterProjectionRecovers);
    }

    [Fact]
    public async Task ShouldAllowGivenAnotherMembersTeamRemovalHasNotReachedPermissionProjection()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        var events = new InMemoryEventStore();
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var memberId = RbacIds.Member(tenantId, userId);
        var teamId = BuiltInRbac.AdministratorsTeamId(tenantId);
        var roleId = BuiltInRbac.TenantAdministrationRoleId(tenantId);
        using var services = CreateServices(database.Database, new FixedMembershipDirectory(true), events);
        var permissions = ActivatorUtilities.CreateInstance<CassiePermissionAuthorizer>(services);
        var pattern = EventStreamPattern.ForPattern(tenantId.ToString());
        await SeedActiveTeamGrantAsync(permissions, tenantId, userId, teamId, roleId);
        var otherMemberId = RbacIds.Member(tenantId, Uuid.CreateVersion4());
        var assignmentId = RbacIds.TeamMember(tenantId, teamId, otherMemberId);
        DomainEvent removal = TeamMemberFacts.Removed(tenantId, teamId, otherMemberId, Uuid.Empty, Uuid.CreateVersion4());
        removal.AttachMetadata(new DomainEventMetadata(Uuid.CreateVersion4(), assignmentId, 1,
            DateTimeOffset.UtcNow));
        await events.AppendAsync(new EventStreamAddress(tenantId.ToString(), "rbac-team-members",
            assignmentId.ToString()), 0, [removal], TestContext.Current.CancellationToken);

        // Act
        var allowed = await permissions.IsAllowedAsync(tenantId, userId, memberId,
            RbacPermissions.TenantAccess, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(allowed);
    }

    [Fact]
    public async Task ShouldAllowGivenUnprojectedProgramEventDoesNotChangePermissions()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var memberId = RbacIds.Member(tenantId, userId);
        var teamId = BuiltInRbac.AdministratorsTeamId(tenantId);
        var roleId = BuiltInRbac.TenantAdministrationRoleId(tenantId);
        var events = new InMemoryEventStore();
        using var services = CreateServices(database.Database,
            new FixedMembershipDirectory(true), events);
        var permissions = ActivatorUtilities.CreateInstance<CassiePermissionAuthorizer>(services);
        await SeedActiveTeamGrantAsync(permissions, tenantId, userId, teamId, roleId);
        var programId = Uuid.CreateVersion4();
        await using var programNative = new ProgramNativeFixture();
        var created = await ProgramSeeds.CreatedAsync(programNative.Content, tenantId, programId, "SOC 2",
            new ProgramPlan(null, null, null, null, null, null), memberId, "Owner",
            DateTimeOffset.UtcNow);
        created.AttachMetadata(new DomainEventMetadata(Uuid.CreateVersion4(), programId, 1,
            DateTimeOffset.UtcNow));
        await events.AppendAsync(new EventStreamAddress(tenantId.ToString(), "programs",
            programId.ToString()), 0, [created], TestContext.Current.CancellationToken);

        // Act
        var allowed = await permissions.IsAllowedAsync(tenantId, userId, memberId,
            RbacPermissions.TenantAccess, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(allowed);
    }

    [Fact]
    public async Task ShouldDenyFirmStaffGivenPersistedPreUpgradePermissionGrant()
    {
        // Arrange: an old permission projection has a grant, while membership says firm_staff.
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var memberId = RbacIds.Member(tenantId, userId);
        var teamId = Uuid.CreateVersion4();
        var roleId = BuiltInRbac.TenantAdministrationRoleId(tenantId);
        var memberships = new FitzTenantMembershipDirectoryReader(new InMemoryKvClient());
        var permissions = new CassiePermissionAuthorizer(database.Database, memberships, new InMemoryEventStore(),
            new FixedMemberAccessEligibility(true));
        var permissionIdentity = new CheckpointIdentity("PermissionProjection",
            EventStreamPattern.ForPattern(tenantId.ToString()));
        await using (var batch = await permissions.BeginAsync(new ProjectionBatchContext(
                         permissionIdentity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await permissions.ApplyAsync(MemberFacts.Registered(tenantId, memberId, userId), TestContext.Current.CancellationToken);
            await permissions.ApplyAsync(RbacFacts.TeamDefinedFact(tenantId, teamId, "Administrators"), TestContext.Current.CancellationToken);
            await permissions.ApplyAsync(RbacFacts.RoleDefinedFact(tenantId, roleId, "Tenant Administration"), TestContext.Current.CancellationToken);
            await permissions.ApplyAsync(TeamMemberFacts.Assigned(tenantId, teamId, memberId), TestContext.Current.CancellationToken);
            await permissions.ApplyAsync(RbacTeamRoleFacts.Assigned(tenantId, teamId, roleId), TestContext.Current.CancellationToken);
            await permissions.ApplyAsync(RbacPermissionFacts.Assigned(tenantId, roleId, RbacPermissions.TenantAccess), TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        var membershipIdentity = new CheckpointIdentity("TenantMembership",
            EventStreamPattern.ForPattern(tenantId.ToString()));
        await using (var batch = await memberships.BeginAsync(new ProjectionBatchContext(
                         membershipIdentity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await memberships.ApplyAsync(MemberFacts.Registered(tenantId, memberId, userId,
                "firm_staff"), TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        // Act
        var allowed = await permissions.IsAllowedAsync(tenantId, userId, memberId,
            RbacPermissions.TenantAccess, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(allowed);
    }

    [Fact]
    public async Task ShouldAuthorizeGivenEquivalentPermissionText()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        var tenant = Uuid.CreateVersion4();
        var user = Uuid.CreateVersion4();
        await using var permissions = new CassiePermissionAuthorizer(database.Database,
            new FixedMembershipDirectory(true), new InMemoryEventStore(), new FixedMemberAccessEligibility(true));
        await SeedActiveTeamGrantAsync(permissions, tenant, user, BuiltInRbac.AdministratorsTeamId(tenant),
            BuiltInRbac.TenantAdministrationRoleId(tenant));

        // Act
        var canonical = await permissions.IsAllowedAsync(tenant, user, RbacIds.Member(tenant, user), RbacPermissions.TenantAccess, TestContext.Current.CancellationToken);
        var equivalent = await permissions.IsAllowedAsync(tenant, user, RbacIds.Member(tenant, user), "  " + RbacPermissions.TenantAccess.ToUpperInvariant() + "  ", TestContext.Current.CancellationToken);

        // Assert
        Assert.True(canonical);
        Assert.True(equivalent);
    }

    static ServiceProvider CreateServices(CassieProjectionDatabase database,
        ITenantMembershipDirectoryReader memberships, IDomainEventReader events) =>
        new ServiceCollection()
            .AddSingleton(database)
            .AddSingleton(memberships)
            .AddSingleton(events)
            .AddSingleton<IMemberAccessEligibility>(new FixedMemberAccessEligibility(true))
            .BuildServiceProvider();

    static async Task SeedActiveTeamGrantAsync(CassiePermissionAuthorizer permissions,
        Uuid tenantId, Uuid userId, Uuid teamId, Uuid roleId)
    {
        var pattern = EventStreamPattern.ForPattern(tenantId.ToString());
        var identity = new CheckpointIdentity("PermissionProjection", pattern);
        await using var batch = await permissions.BeginAsync(new ProjectionBatchContext(
            identity, ProjectionCheckpoint.Start));
        await permissions.ApplyAsync(MemberFacts.Registered(tenantId,
            RbacIds.Member(tenantId, userId), userId));
        await permissions.ApplyAsync(RbacFacts.TeamDefinedFact(tenantId, teamId, "Administrators"));
        await permissions.ApplyAsync(RbacFacts.RoleDefinedFact(tenantId, roleId, "Org Admin"));
        await permissions.ApplyAsync(TeamMemberFacts.Assigned(tenantId, teamId,
            RbacIds.Member(tenantId, userId)));
        await permissions.ApplyAsync(RbacTeamRoleFacts.Assigned(tenantId, teamId, roleId));
        await permissions.ApplyAsync(RbacPermissionFacts.Assigned(tenantId, roleId, RbacPermissions.TenantAccess));
        await batch.CommitAsync(ProjectionCheckpoint.Start);
    }

    sealed class ProjectionInterleavingReader(Func<Task> projectRevocation) : IDomainEventReader
    {
        public bool Interleaved { get; private set; }

        public IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamAddress stream,
            ulong fromVersion, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public async IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamPattern pattern,
            EventCursor after, [EnumeratorCancellation] CancellationToken ct = default)
        {
            await projectRevocation();
            Interleaved = true;
            yield break;
        }
    }

    sealed class SuspensionAfterScanReader(IDomainEventReader inner, Func<Task> suspend)
        : IDomainEventReader
    {
        public bool Interleaved { get; private set; }

        public IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamAddress stream,
            ulong fromVersion, CancellationToken ct = default) =>
            inner.ReadAsync(stream, fromVersion, ct);

        public async IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamPattern pattern,
            EventCursor after, [EnumeratorCancellation] CancellationToken ct = default)
        {
            try
            {
                await foreach (var record in inner.ReadAsync(pattern, after, ct)
                                   .WithCancellation(ct))
                    yield return record;
            }
            finally
            {
                await suspend();
                Interleaved = true;
            }
        }
    }
}
