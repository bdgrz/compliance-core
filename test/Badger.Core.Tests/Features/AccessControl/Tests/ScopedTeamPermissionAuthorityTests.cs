using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Tenants.Aggregates;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Cntryl.Portia.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;

namespace Badger.Tests.Features.AccessControl.Tests;

public sealed class ScopedTeamPermissionAuthorityTests
{
    static readonly ActorAttribution Administrator = new("administrator", "bdgrz");

    [Fact]
    public async Task ShouldUseTeamOwnersGivenProductionPermissionComposition()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddCompliance(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Fitz:Endpoint"] = "ws://127.0.0.1:1/ws",
            ["Fitz:ApplicationName"] = "compliance",
            ["Cassie:ConnectionString"] = "Host=127.0.0.1;Port=1;Database=postgres;Username=root;Password=test;SSL Mode=Disable",
        }).Build());
        var events = new InMemoryEventStore();
        services.AddSingleton<IEventStore>(events);
        services.AddSingleton<IDomainEventReader>(events);
        services.AddSingleton<IKvClient>(new InMemoryKvClient());
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await using var scope = provider.CreateAsyncScope();

        // Act
        var permissions = scope.ServiceProvider.GetRequiredService<IPermissionAuthorizer>();
        var programs = scope.ServiceProvider.GetRequiredService<IAccessGrantPermissionAuthorizer>();
        var roles = scope.ServiceProvider.GetRequiredService<IAccessGrantRolePermissionAuthorizer>();
        var resources = scope.ServiceProvider.GetRequiredService<IAccessGrantScopePermissionAuthorizer>();

        // Assert
        Assert.IsType<TeamRolePermissionAuthorizer>(permissions);
        Assert.Same(permissions, programs);
        Assert.Same(permissions, roles);
        Assert.Same(permissions, resources);
    }

    [Theory]
    [InlineData("client_personnel", "organization", true, true)]
    [InlineData("client_personnel", "program", false, true)]
    [InlineData("guest", "organization", false, true)]
    [InlineData("guest", "other_program", false, false)]
    public async Task ShouldApplyScopeAndGuestCapGivenAuthoritativeTeamRole(string affiliation,
        string kind, bool organizationExpected, bool programExpected)
    {
        // Arrange
        await using var provider = RbacManagementServices.Build(true, portia => portia.AddRequestHandler<RegisterMemberHandler>());
        await using var scope = provider.CreateAsyncScope();
        var tenant = Uuid.CreateVersion4();
        var user = Uuid.CreateVersion4();
        var memberId = RbacIds.Member(tenant, user);
        var team = Uuid.CreateVersion4();
        var role = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var actor = new ActorAttribution("administrator", "bdgrz");
        var guestExpiry = DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime).AddDays(30);
        await RbacManagementServices.SeedAsync(provider, new Tenant(tenant), owner =>
        {
            Assert.True(owner.Register(user, "Acme", "scope-test").IsSuccess);
            return owner.ConfirmSlug("scope-test");
        });
        Assert.True((await scope.ServiceProvider.GetRequiredService<IRequestBus>().SendAsync(
            new RegisterMember(Uuid.CreateVersion4(), tenant, user, affiliation,
                affiliation == "guest" ? guestExpiry : null,
                affiliation == "guest" ? [program] : null), RequestActor.System, TestContext.Current.CancellationToken)).IsSuccess);
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var member = await reader.HydrateAsync(new Member(tenant, user), TestContext.Current.CancellationToken);
        await RbacManagementServices.SeedAsync(provider, new Team(tenant, team), owner => owner.Define("Reviewers"));
        await RbacManagementServices.SeedAsync(provider, new Role(tenant, role), owner => owner.Define("Custom role"));
        await RbacManagementServices.SeedAsync(provider, new TeamMember(tenant, team, memberId), owner => owner.Assign(member.MembershipEpisodeId));
        var command = Uuid.CreateVersion4();
        var assignmentScope = new AccessGrantScope(kind == "organization" ? AccessGrantScopeKind.Organization : AccessGrantScopeKind.Program,
            kind == "organization" ? tenant : kind == "other_program" ? Uuid.CreateVersion4() : program);
        await RbacManagementServices.SeedAsync(provider, new TeamRole(tenant, team, role, command, assignmentScope), owner => owner.Assign(command, 0, actor));
        var permission = Uuid.CreateVersion4();
        await RbacManagementServices.SeedAsync(provider, new RolePermission(tenant, role, RbacPermissions.ProgramManage, permission),
            owner => owner.Assign(permission, 0, actor));
        var authorizer = new TeamRolePermissionAuthorizer(reader, scope.ServiceProvider.GetRequiredService<IDomainEventReader>(), TimeProvider.System);

        // Act
        var organizationAllowed = await authorizer.IsAllowedAsync(tenant, user, memberId, RbacPermissions.ProgramManage,
            TestContext.Current.CancellationToken);
        var programAllowed = await authorizer.IsAllowedAsync(tenant, user, memberId, program, RbacPermissions.ProgramManage,
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(organizationExpected, organizationAllowed);
        Assert.Equal(programExpected, programAllowed);
    }

    [Fact]
    public async Task ShouldKeepRelationshipAuthorityTenantLocalGivenSameUserTeamAndRoleIds()
    {
        // Arrange
        await using var provider = RbacManagementServices.Build(true,
            portia => portia.AddRequestHandler<RegisterMemberHandler>());
        await using var scope = provider.CreateAsyncScope();
        var firstTenant = Uuid.CreateVersion4();
        var secondTenant = Uuid.CreateVersion4();
        var user = Uuid.CreateVersion4();
        var team = Uuid.CreateVersion4();
        var role = Uuid.CreateVersion4();
        await SeedActiveTenantAsync(provider, firstTenant);
        await SeedActiveTenantAsync(provider, secondTenant);
        await SeedPermissionPathAsync(provider, firstTenant, user, team, role, assignRoleToTeam: true);
        await SeedPermissionPathAsync(provider, secondTenant, user, team, role, assignRoleToTeam: false);

        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var authorizer = new TeamRolePermissionAuthorizer(reader,
            scope.ServiceProvider.GetRequiredService<IDomainEventReader>(), TimeProvider.System);
        var memberId = RbacIds.Member(firstTenant, user);

        // Act
        var allowedInOwnerTenant = await authorizer.IsAllowedAsync(firstTenant, user, memberId,
            RbacPermissions.ProgramManage, TestContext.Current.CancellationToken);
        var allowedAcrossTenantBoundary = await authorizer.IsAllowedAsync(secondTenant, user,
            RbacIds.Member(secondTenant, user), RbacPermissions.ProgramManage,
            TestContext.Current.CancellationToken);

        // Assert
        Assert.True(allowedInOwnerTenant);
        Assert.False(allowedAcrossTenantBoundary);
    }

    [Fact]
    public async Task ShouldStopGrantingPermissionGivenRolePermissionRemoval()
    {
        // Arrange
        await using var provider = RbacManagementServices.Build(true,
            portia => portia.AddRequestHandler<RegisterMemberHandler>());
        await using var scope = provider.CreateAsyncScope();
        var tenant = Uuid.CreateVersion4();
        var user = Uuid.CreateVersion4();
        var team = Uuid.CreateVersion4();
        var role = Uuid.CreateVersion4();
        await SeedActiveTenantAsync(provider, tenant);
        var permissionAssignment = await SeedPermissionPathAsync(provider, tenant, user, team, role,
            assignRoleToTeam: true);
        var authorizer = new TeamRolePermissionAuthorizer(
            scope.ServiceProvider.GetRequiredService<IAggregateReader>(),
            scope.ServiceProvider.GetRequiredService<IDomainEventReader>(), TimeProvider.System);
        var memberId = RbacIds.Member(tenant, user);
        var allowedBeforeRemoval = await authorizer.IsAllowedAsync(tenant, user, memberId,
            RbacPermissions.ProgramManage, TestContext.Current.CancellationToken);
        var removalCommand = Uuid.CreateVersion4();

        // Act
        await RbacManagementServices.SeedAsync(provider,
            new RolePermission(tenant, role, RbacPermissions.ProgramManage, removalCommand),
            permission => permission.Remove(removalCommand, 1, permissionAssignment, Administrator));
        var allowedAfterRemoval = await authorizer.IsAllowedAsync(tenant, user, memberId,
            RbacPermissions.ProgramManage, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(allowedBeforeRemoval);
        Assert.False(allowedAfterRemoval);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task ShouldRequireActiveTeamAndRoleOwnersGivenPersistedTeamRoleAssignment(bool defineTeam,
        bool defineRole)
    {
        // Arrange
        await using var provider = RbacManagementServices.Build(true,
            portia => portia.AddRequestHandler<RegisterMemberHandler>());
        await using var scope = provider.CreateAsyncScope();
        var tenant = Uuid.CreateVersion4();
        var user = Uuid.CreateVersion4();
        var team = Uuid.CreateVersion4();
        var role = Uuid.CreateVersion4();
        await SeedActiveTenantAsync(provider, tenant);
        await SeedPermissionPathAsync(provider, tenant, user, team, role, assignRoleToTeam: true,
            defineTeam: defineTeam, defineRole: defineRole);
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var authorizer = new TeamRolePermissionAuthorizer(reader,
            scope.ServiceProvider.GetRequiredService<IDomainEventReader>(), TimeProvider.System);
        var memberId = RbacIds.Member(tenant, user);
        var allowedBeforeOwnerActivation = await authorizer.IsAllowedAsync(tenant, user, memberId,
            RbacPermissions.ProgramManage, TestContext.Current.CancellationToken);

        // Act
        if (!defineTeam)
            await RbacManagementServices.SeedAsync(provider, new Team(tenant, team), owner => owner.Define("Reviewers"));
        if (!defineRole)
            await RbacManagementServices.SeedAsync(provider, new Role(tenant, role), owner => owner.Define("Reviewer"));
        var allowedAfterOwnerActivation = await authorizer.IsAllowedAsync(tenant, user, memberId,
            RbacPermissions.ProgramManage, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(allowedBeforeOwnerActivation);
        Assert.True(allowedAfterOwnerActivation);
    }

    static async Task SeedActiveTenantAsync(IServiceProvider provider, Uuid tenant)
    {
        await RbacManagementServices.SeedAsync(provider, new Tenant(tenant), owner =>
        {
            var registration = owner.Register(Uuid.CreateVersion4(), "Acme", "acme");
            return registration.IsSuccess ? owner.ConfirmSlug("acme") : Result.Failure(registration.Error!);
        });
    }

    static async Task<Uuid> SeedPermissionPathAsync(IServiceProvider provider, Uuid tenant, Uuid user,
        Uuid team, Uuid role, bool assignRoleToTeam, bool defineTeam = true, bool defineRole = true)
    {
        await using var scope = provider.CreateAsyncScope();
        var bus = scope.ServiceProvider.GetRequiredService<IRequestBus>();
        var registration = await bus.SendAsync(new RegisterMember(Uuid.CreateVersion4(), tenant, user),
            RequestActor.System, TestContext.Current.CancellationToken);
        Assert.True(registration.IsSuccess, registration.Error?.Message);
        var member = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new Member(tenant, user), TestContext.Current.CancellationToken);

        if (defineTeam)
            await RbacManagementServices.SeedAsync(provider, new Team(tenant, team), owner => owner.Define("Reviewers"));
        if (defineRole)
            await RbacManagementServices.SeedAsync(provider, new Role(tenant, role), owner => owner.Define("Reviewer"));
        await RbacManagementServices.SeedAsync(provider, new TeamMember(tenant, team, RbacIds.Member(tenant, user)),
            owner => owner.Assign(member.MembershipEpisodeId));
        if (assignRoleToTeam)
        {
            var assignment = Uuid.CreateVersion4();
            await RbacManagementServices.SeedAsync(provider,
                new TeamRole(tenant, team, role, assignment,
                    new AccessGrantScope(AccessGrantScopeKind.Organization, tenant)),
                owner => owner.Assign(assignment, 0, Administrator));
        }

        var permissionAssignment = Uuid.CreateVersion4();
        await RbacManagementServices.SeedAsync(provider,
            new RolePermission(tenant, role, RbacPermissions.ProgramManage, permissionAssignment),
            owner => owner.Assign(permissionAssignment, 0, Administrator));
        return permissionAssignment;
    }
}
