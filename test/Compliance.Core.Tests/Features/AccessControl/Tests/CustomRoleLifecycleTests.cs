using Bdgrz.Compliance.Features.AccessControl.Aggregates;
using Bdgrz.Compliance.Features.AccessControl.Authorizers;
using Bdgrz.Compliance.Features.AccessControl.Commands;
using Bdgrz.Compliance.Features.AccessControl.Contracts;
using Bdgrz.Compliance.Features.AccessControl.Events;
using Bdgrz.Compliance.Features.AccessControl.Handlers;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.AccessControl.Projections;
using Bdgrz.Compliance.Features.AccessControl.Services;
using Bdgrz.Compliance.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Bdgrz.Compliance.Tests.Features.AccessControl.Tests;

public sealed class CustomRoleLifecycleTests
{
    [Fact]
    public async Task ShouldCreateRenameAndDeleteCustomRoleGivenCurrentOrgAdministrator()
    {
        // Arrange
        await using var provider = RbacManagementServices.Build(true, portia => portia
            .AddRequestHandler<DefineRoleHandler>().AddRequestHandler<RenameRoleHandler>()
            .AddRequestHandler<DeleteRoleHandler>());
        await using var scope = provider.CreateAsyncScope();
        var tenant = Uuid.CreateVersion4();
        var role = Uuid.CreateVersion4();
        var actor = RbacManagementServices.Actor();
        var bus = scope.ServiceProvider.GetRequiredService<IRequestBus>();
        var define = new DefineRole(tenant, role, "Control reviewers");
        var rename = new RenameRole(tenant, role, "Evidence reviewers", 1);

        // Act
        var created = await bus.SendAsync(define, actor, ct: TestContext.Current.CancellationToken);
        var renamed = await bus.SendAsync(rename, actor, ct: TestContext.Current.CancellationToken);
        var renamedRetry = await bus.SendAsync(rename, actor, ct: TestContext.Current.CancellationToken);
        var changed = await bus.SendAsync(rename with { Name = "Changed intent" }, actor, ct: TestContext.Current.CancellationToken);
        var deleted = await bus.SendAsync(new DeleteRole(tenant, role), actor, ct: TestContext.Current.CancellationToken);
        var defineRetry = await bus.SendAsync(define, actor, ct: TestContext.Current.CancellationToken);
        var retained = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new Role(tenant, role), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(created.IsSuccess, created.Error?.Message);
        Assert.True(renamed.IsSuccess, renamed.Error?.Message);
        Assert.True(renamedRetry.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, changed.Error?.Kind);
        Assert.True(deleted.IsSuccess);
        Assert.True(defineRetry.IsSuccess);
        Assert.False(retained.IsActive);
        Assert.Equal(3UL, retained.Version);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRefuseBuiltInRoleRenameWithoutFactGivenHumanOrSystemActor(bool system)
    {
        // Arrange
        await using var provider = RbacManagementServices.Build(true, portia => portia
            .AddRequestHandler<DefineRoleHandler>().AddRequestHandler<RenameRoleHandler>());
        await using var scope = provider.CreateAsyncScope();
        var tenant = Uuid.CreateVersion4();
        var role = BuiltInRbac.ViewerRoleId(tenant);
        var bus = scope.ServiceProvider.GetRequiredService<IRequestBus>();
        Assert.True((await bus.SendAsync(new DefineRole(tenant, role, "Viewer"), RequestActor.System, ct: TestContext.Current.CancellationToken)).IsSuccess);

        // Act
        var result = await bus.SendAsync(new RenameRole(tenant, role, "Modified", 1), system ? RequestActor.System : RbacManagementServices.Actor(), ct: TestContext.Current.CancellationToken);
        var retained = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new Role(tenant, role), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(1UL, retained.Version);
        Assert.True(retained.IsActive);
    }

    [Fact]
    public void ShouldRefuseBuiltInRoleRenameGivenDirectOwnerInvocation()
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var role = new Role(tenant, BuiltInRbac.ViewerRoleId(tenant));

        // Act
        var result = role.PrepareRename("Modified");

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Empty(new AggregateScenario<Role>(role).PendingEvents);
    }

    [Fact]
    public void ShouldKeepProgramRoleOutOfOrganizationPermissionGivenScopedAssignment()
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var user = Uuid.CreateVersion4();
        var member = RbacIds.Member(tenant, user);
        var team = Uuid.CreateVersion4();
        var role = Uuid.CreateVersion4();
        var scope = new AccessGrantScope(AccessGrantScopeKind.Program, Uuid.CreateVersion4());
        var state = new PermissionProjectionState();
        state.Apply(MemberFacts.Registered(tenant, member, user));
        state.Apply(RbacFacts.TeamDefinedFact(tenant, team, "Reviewers"));
        state.Apply(RbacFacts.RoleDefinedFact(tenant, role, "Control reviewers"));
        state.Apply(TeamMemberFacts.Assigned(tenant, team, member));
        state.Apply(RbacTeamRoleFacts.Assigned(tenant, team, role) with { Scope = scope });
        state.Apply(RbacPermissionFacts.Assigned(tenant, role, RbacPermissions.ProgramManage));

        // Act
        var grants = state.Materialize();
        var explanation = state.Explain(member);

        // Assert
        Assert.Empty(grants);
        Assert.Equal(scope, Assert.Single(explanation).Scope);
    }

    [Fact]
    public void ShouldMaterializeCustomRolePermissionGivenActiveTeamAndRole()
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var user = Uuid.CreateVersion4();
        var member = RbacIds.Member(tenant, user);
        var team = Uuid.CreateVersion4();
        var role = Uuid.CreateVersion4();
        var state = new PermissionProjectionState();
        state.Apply(MemberFacts.Registered(tenant, member, user));
        state.Apply(RbacFacts.TeamDefinedFact(tenant, team, "Reviewers"));
        state.Apply(RbacFacts.RoleDefinedFact(tenant, role, "Control reviewers"));
        state.Apply(TeamMemberFacts.Assigned(tenant, team, member));
        state.Apply(RbacTeamRoleFacts.Assigned(tenant, team, role));
        state.Apply(RbacPermissionFacts.Assigned(tenant, role, RbacPermissions.ProgramManage));

        // Act
        var grants = state.Materialize();
        var explanation = state.Explain(member);

        // Assert
        Assert.Contains(grants, grant => grant.MemberId == member && grant.Permission == RbacPermissions.ProgramManage);
        Assert.Equal(role, Assert.Single(explanation).RoleId);
    }
}
