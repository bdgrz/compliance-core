using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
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
using Badger.Tests.Features.AccessReviews.Tests;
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
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.AccessControl.Reactors;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.AccessControl.Tests;

public sealed class RoleCleanupReactorTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid RoleId = Uuid.CreateVersion4();

    [Fact]
    public async Task ShouldRemoveEveryRelationshipGivenDeletedRoleAndNoProjection()
    {
        // Arrange
        await using var provider = Build();
        await DefineAndDeleteAsync(provider, [], RoleId);
        var permissions = Enumerable.Range(0, 205).Select(index => $"controls.item{index:000}").ToArray();
        var teams = new[] { Uuid.CreateVersion4(), Uuid.CreateVersion4() };
        // Historical permissions can predate the product catalog. Cleanup must still discover
        // every old relationship even though a new assignment of these names is now refused.
        foreach (var permission in permissions)
        {
            var owner = new RolePermission(TenantId, RoleId, permission);
            var fact = DomainEventSeed.Attach(RbacPermissionFacts.Assigned(TenantId, RoleId, permission), owner.Id, 1);
            await provider.GetRequiredService<IEventStore>().AppendAsync(owner.Stream, 0, [fact], TestContext.Current.CancellationToken);
        }
        foreach (var team in teams)
            await RbacTeamRoleFacts.GrantAsync(provider, TenantId, team, RoleId);

        // Act
        await CleanupReactorHost.RunAsync(provider, TenantId, EventStreamPattern.ForTenant("rbac-roles"), Create);

        // Assert
        foreach (var permission in permissions)
            Assert.False((await CleanupReactorHost.ReadAsync(provider,
                new RolePermission(TenantId, RoleId, permission))).IsAssigned);
        foreach (var team in teams)
            Assert.False((await CleanupReactorHost.ReadAsync(provider, new TeamRole(TenantId, team, RoleId))).IsAssigned);
    }

    [Fact]
    public async Task ShouldRemoveRelationshipsGivenDeletedRoleWhileTheProjectionIsEmpty()
    {
        // Arrange
        await using var provider = Build();
        await DefineAndDeleteAsync(provider, [], RoleId);
        await RbacPermissionFacts.GrantAsync(provider, TenantId, RoleId, RbacPermissions.ProgramManage);
        var team = Uuid.CreateVersion4();
        await RbacTeamRoleFacts.GrantAsync(provider, TenantId, team, RoleId);
        var scenario = new ReactorScenario(new TenantId(TenantId.ToString())).Given(await DeletedFactAsync(provider));

        // Act
        await RunWithRecordingBusAsync(provider, scenario);

        // Assert
        Assert.Equal(2, scenario.SentRequests.Count);
        var permission = Assert.Single(scenario.SentRequests.OfType<RemoveRolePermission>());
        Assert.Equal(RbacPermissions.ProgramManage, permission.Permission);
        Assert.Equal((await CleanupReactorHost.ReadAsync(provider,
            new RolePermission(TenantId, RoleId, RbacPermissions.ProgramManage))).Version,
            permission.ExpectedRevision);
        var teamRole = Assert.Single(scenario.SentRequests.OfType<RemoveTeamRole>());
        Assert.Equal(team, teamRole.TeamId);
    }

    [Fact]
    public async Task ShouldBindRemovalToTheDiscoveredEpisodeGivenCleanupReplay()
    {
        // Arrange
        await using var provider = Build();
        await DefineAndDeleteAsync(provider, [], RoleId);
        await RbacPermissionFacts.GrantAsync(provider, TenantId, RoleId, RbacPermissions.ProgramManage);
        await RbacTeamRoleFacts.GrantAsync(provider, TenantId, Uuid.CreateVersion4(), RoleId);
        var trigger = await DeletedFactAsync(provider);
        var first = new ReactorScenario(new TenantId(TenantId.ToString())).Given(trigger);
        var replay = new ReactorScenario(new TenantId(TenantId.ToString())).Given(trigger);

        // Act
        await RunWithRecordingBusAsync(provider, first);
        await RunWithRecordingBusAsync(provider, replay);

        // Assert
        var permission = await CleanupReactorHost.ReadAsync(provider, new RolePermission(TenantId, RoleId, RbacPermissions.ProgramManage));
        Assert.Equal(first.SentRequests.Count, replay.SentRequests.Count);
        var removal = Assert.IsType<RemoveRolePermission>(first.SentRequests.First(static request => request is RemoveRolePermission));
        Assert.Equal(removal, replay.SentRequests.First(static request => request is RemoveRolePermission));
        Assert.Equal(permission.Version, removal.ExpectedRevision);
        Assert.NotEqual(Uuid.Empty, removal.OperationId);
        var teamRemoval = Assert.IsType<RemoveTeamRole>(first.SentRequests.First(static request => request is RemoveTeamRole));
        Assert.Equal(teamRemoval, replay.SentRequests.First(static request => request is RemoveTeamRole));
    }

    [Fact]
    public async Task ShouldDispatchNothingGivenAnAlreadyEmptyRole()
    {
        // Arrange
        await using var provider = Build();
        await DefineAndDeleteAsync(provider, [], RoleId);
        var scenario = new ReactorScenario(new TenantId(TenantId.ToString())).Given(await DeletedFactAsync(provider));

        // Act
        await RunWithRecordingBusAsync(provider, scenario);

        // Assert
        Assert.Empty(scenario.SentRequests);
    }

    [Fact]
    public async Task ShouldIgnoreRelationshipsGivenOtherRolesAndAlreadyRemovedOnes()
    {
        // Arrange
        await using var provider = Build();
        var other = Uuid.CreateVersion4();
        await DefineAndDeleteAsync(provider, [other], RoleId);
        await RbacPermissionFacts.GrantAsync(provider, TenantId, other, RbacPermissions.ProgramManage);
        await RbacTeamRoleFacts.GrantAsync(provider, TenantId, Uuid.CreateVersion4(), other);
        await RbacPermissionFacts.GrantAsync(provider, TenantId, RoleId, RbacPermissions.ProgramManage);
        await RbacPermissionFacts.RevokeAsync(provider, TenantId, RoleId, RbacPermissions.ProgramManage);

        // Act
        await CleanupReactorHost.RunAsync(provider, TenantId, EventStreamPattern.ForTenant("rbac-roles"), Create);

        // Assert
        Assert.True((await CleanupReactorHost.ReadAsync(provider, new RolePermission(TenantId, other, RbacPermissions.ProgramManage))).IsAssigned);
        var records = await RecordsAsync(provider, "rbac-role-permissions");
        Assert.Single(records.Select(static record => record.Event).OfType<RolePermissionRemoved>(),
            removed => removed.RoleId == RoleId);
    }

    [Fact]
    public async Task ShouldKeepTheNewerPermissionEpisodeGivenReassignmentAfterTheScan()
    {
        // Arrange
        var store = new ScanHookEventStore();
        await using var provider = Build(store);
        await DefineAndDeleteAsync(provider, [], RoleId);
        await RbacPermissionFacts.GrantAsync(provider, TenantId, RoleId, RbacPermissions.ProgramManage);
        var old = (await CleanupReactorHost.ReadAsync(provider, new RolePermission(TenantId, RoleId, RbacPermissions.ProgramManage)))
            .AssignmentId;
        store.AfterNextScan(EventStreamPattern.ForPattern(TenantId.ToString(), "rbac-role-permissions"), async () =>
        {
            await RbacPermissionFacts.RevokeAsync(provider, TenantId, RoleId, RbacPermissions.ProgramManage);
            await RbacPermissionFacts.GrantAsync(provider, TenantId, RoleId, RbacPermissions.ProgramManage);
        });

        // Act
        await CleanupReactorHost.RunAsync(provider, TenantId, EventStreamPattern.ForTenant("rbac-roles"), Create);

        // Assert
        var current = await CleanupReactorHost.ReadAsync(provider, new RolePermission(TenantId, RoleId, RbacPermissions.ProgramManage));
        Assert.True(current.IsAssigned);
        Assert.NotEqual(old, current.AssignmentId);
    }

    [Fact]
    public async Task ShouldKeepTheNewerTeamRoleEpisodeGivenReassignmentAfterTheScan()
    {
        // Arrange
        var store = new ScanHookEventStore();
        await using var provider = Build(store);
        await DefineAndDeleteAsync(provider, [], RoleId);
        var team = Uuid.CreateVersion4();
        await RbacTeamRoleFacts.GrantAsync(provider, TenantId, team, RoleId);
        var old = (await CleanupReactorHost.ReadAsync(provider, new TeamRole(TenantId, team, RoleId))).AssignmentId;
        store.AfterNextScan(EventStreamPattern.ForPattern(TenantId.ToString(), "rbac-team-roles"), async () =>
        {
            await RbacTeamRoleFacts.RevokeAsync(provider, TenantId, team, RoleId);
            await RbacTeamRoleFacts.GrantAsync(provider, TenantId, team, RoleId);
        });

        // Act
        await CleanupReactorHost.RunAsync(provider, TenantId, EventStreamPattern.ForTenant("rbac-roles"), Create);

        // Assert
        var current = await CleanupReactorHost.ReadAsync(provider, new TeamRole(TenantId, team, RoleId));
        Assert.True(current.IsAssigned);
        Assert.NotEqual(old, current.AssignmentId);
    }

    static RoleCleanupReactor Create(IRequestBus bus, IDomainEventReader events, IAggregateReader reader) =>
        new(bus, events, reader);

    static ServiceProvider Build(IEventStore? store = null) => RbacManagementServices.Build(allowed: true,
        portia => portia.AddRequestHandler<RemoveRolePermissionHandler>().AddRequestHandler<RemoveTeamRoleHandler>(),
        store);

    static async Task DefineAndDeleteAsync(IServiceProvider provider, Uuid[] otherRoles, Uuid roleId)
    {
        await CleanupReactorHost.SeedAsync(provider, new Role(TenantId, roleId), role => role.Define("Reviewer"));
        foreach (var other in otherRoles)
            await CleanupReactorHost.SeedAsync(provider, new Role(TenantId, other), role => role.Define("Other"));
        await CleanupReactorHost.SeedAsync(provider, new Role(TenantId, roleId), role => role.Delete());
    }

    static async Task<RoleDeleted> DeletedFactAsync(IServiceProvider provider) =>
        Assert.Single((await RecordsAsync(provider, "rbac-roles")).Select(static record => record.Event)
            .OfType<RoleDeleted>());

    static async Task<List<DomainEventRecord>> RecordsAsync(IServiceProvider provider, string area)
    {
        var records = new List<DomainEventRecord>();
        await foreach (var record in provider.GetRequiredService<IDomainEventReader>()
                           .ReadAsync(EventStreamPattern.ForPattern(TenantId.ToString(), area), EventCursor.Start,
                               CancellationToken.None))
            records.Add(record);
        return records;
    }

    static async Task RunWithRecordingBusAsync(ServiceProvider provider, ReactorScenario scenario)
    {
        await using var scope = provider.CreateAsyncScope();
        await scenario.RunAsync<RoleCleanupReactor>(builder =>
        {
            builder.Services.AddSingleton<IRequestBus>(TypedReactionBus.For(scenario));
            builder.Services.AddSingleton<IDomainEventReader>(scope.ServiceProvider.GetRequiredService<IDomainEventReader>());
            builder.Services.AddSingleton<IAggregateReader>(scope.ServiceProvider.GetRequiredService<IAggregateReader>());
            builder.AddReactor<RoleCleanupReactor>(nameof(RoleCleanupReactor),
                EventStreamPattern.ForTenant("rbac-roles"));
        });
    }
}
