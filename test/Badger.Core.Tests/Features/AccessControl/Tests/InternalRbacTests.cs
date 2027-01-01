using System.Globalization;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Projections;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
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
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.AccessControl.Tests;

public sealed class InternalRbacTests
{
    static readonly Uuid TenantId = Id("11f455d2-fb10-4f28-a157-23e18e706e70");
    static readonly Uuid UserId = Id("0862062f-97e9-45de-a312-0f884c48180d");
    static readonly Uuid TeamId = Id("2cc8e854-a49a-42a1-9581-d0622de3d5c3");
    static readonly Uuid RoleId = Uuid.CreateVersion4();

    [Fact]
    public void ShouldGrantAdditivePermissionsGivenTeamRolePath()
    {
        // Arrange
        var member = new Member(TenantId, UserId);
        var team = new Team(TenantId, TeamId);
        var teamMember = new TeamMember(TenantId, TeamId, member.Id);
        var role = new Role(TenantId, RoleId);
        var readId = Uuid.CreateVersion4();
        var manageId = Uuid.CreateVersion4();
        var read = new RolePermission(TenantId, RoleId, "program.manage", readId);
        var manage = new RolePermission(TenantId, RoleId, "application_inventory.manage", manageId);
        var teamRoleId = Uuid.CreateVersion4();
        var teamRole = new TeamRole(TenantId, TeamId, RoleId, teamRoleId);
        _ = member.Register();
        _ = team.Define("Compliance administrators");
        _ = teamMember.Assign(member.MembershipEpisodeId);
        _ = role.Define("Compliance administrator");
        _ = read.Assign(readId, 0, RbacPermissionFacts.Actor);
        _ = manage.Assign(manageId, 0, RbacPermissionFacts.Actor);
        _ = teamRole.Assign(teamRoleId, 0, RbacTeamRoleFacts.Actor);

        // Act
        var permissions = PermissionsFor(member.Id, member, team, teamMember, role, read, manage, teamRole);

        // Assert
        Assert.Equal(["application_inventory.manage", "program.manage"], permissions);
    }

    [Fact]
    public void ShouldRejectDirectRoleGrantGivenMember()
    {
        // Arrange
        var assembly = typeof(Role).Assembly;

        // Act
        var roleTypes = assembly.GetTypes();

        // Assert
        Assert.DoesNotContain(
            roleTypes,
            type => type.Namespace == typeof(Role).Namespace && type.Name == "MemberRole");
    }

    [Fact]
    public void ShouldNormalizeIdentitiesGivenPermissionRelationships()
    {
        // Arrange
        var id = Uuid.CreateVersion4();
        var first = new RolePermission(TenantId, RoleId, " Program.Manage ", id);
        var repeated = new RolePermission(TenantId, RoleId, "program.manage");
        var member = new Member(TenantId, UserId);

        // Act
        var assignment = first.Assign(id, 0, RbacPermissionFacts.Actor);

        // Assert
        Assert.Equal(first.Id, repeated.Id);
        Assert.Equal(member.Id, new Member(TenantId, UserId).Id);
        Assert.True(assignment.IsSuccess);
        var assigned = Assert.Single(new AggregateScenario<RolePermission>(first).PendingEvents);
        Assert.Equal("program.manage", assigned.GetType().GetProperty("Permission")?.GetValue(assigned));
    }

    [Fact]
    public void ShouldProtectBuiltInsGivenDeletionAttempt()
    {
        // Arrange
        var team = new Team(TenantId, BuiltInRbac.AdministratorsTeamId(TenantId));
        var role = new Role(TenantId, BuiltInRbac.TenantAdministrationRoleId(TenantId));
        _ = team.Define(BuiltInRbac.AdministratorsTeamName);
        _ = role.Define(BuiltInRbac.TenantAdministrationRoleName);

        // Act
        var teamDeletion = team.Delete();
        var roleDeletion = role.Delete();

        // Assert
        Assert.False(teamDeletion.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, teamDeletion.Error.Kind);
        Assert.False(roleDeletion.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, roleDeletion.Error.Kind);
    }

    [Fact]
    public void ShouldMaterializeAndRevokePermissionGivenRelationshipChanges()
    {
        // Arrange
        var memberId = RbacIds.Member(TenantId, UserId);
        var state = new PermissionProjectionState();
        state.Apply(MemberFacts.Registered(TenantId, memberId, UserId));
        state.Apply(RbacFacts.TeamDefinedFact(TenantId, TeamId, "Reviewers"));
        state.Apply(RbacFacts.RoleDefinedFact(TenantId, RoleId, "Control reviewer"));
        state.Apply(TeamMemberFacts.Assigned(TenantId, TeamId, memberId));
        state.Apply(RbacTeamRoleFacts.Assigned(TenantId, TeamId, RoleId));

        state.Apply(RbacPermissionFacts.Assigned(TenantId, RoleId, "program.manage"));
        Assert.Contains(new PermissionGrant(memberId, "program.manage"), state.Materialize());

        // Act
        state.Apply(RbacFacts.RoleDeletedFact(TenantId, RoleId));

        // Assert

        Assert.Empty(state.Materialize());
    }

    [Fact]
    public void ShouldRevokePermissionGivenMemberLeavesTeam()
    {
        // Arrange
        var memberId = RbacIds.Member(TenantId, UserId);
        var state = new PermissionProjectionState();
        state.Apply(MemberFacts.Registered(TenantId, memberId, UserId));
        state.Apply(RbacFacts.TeamDefinedFact(TenantId, TeamId, "Reviewers"));
        state.Apply(RbacFacts.RoleDefinedFact(TenantId, RoleId, "Control reviewer"));
        state.Apply(TeamMemberFacts.Assigned(TenantId, TeamId, memberId));
        state.Apply(RbacTeamRoleFacts.Assigned(TenantId, TeamId, RoleId));

        state.Apply(RbacPermissionFacts.Assigned(TenantId, RoleId, "program.manage"));
        Assert.Contains(new PermissionGrant(memberId, "program.manage"), state.Materialize());

        // Act
        state.Apply(TeamMemberFacts.Removed(TenantId, TeamId, memberId, Uuid.Empty, Uuid.CreateVersion4()));

        // Assert

        Assert.Empty(state.Materialize());
    }

    [Fact]
    public void ShouldReusePermissionKeyGivenEquivalentStrings()
    {
        // Arrange
        var memberId = RbacIds.Member(TenantId, UserId);

        // Act
        var first = PermissionProjectionKeys.Grant(memberId, " Program.Manage ").ToArray();
        var second = PermissionProjectionKeys.Grant(memberId, "program.manage").ToArray();

        // Assert
        Assert.Equal(first, second);
    }

    static string[] PermissionsFor(Uuid memberId, params Aggregate[] aggregates)
    {
        var graph = new PermissionProjectionState();
        foreach (var aggregate in aggregates)
            foreach (var domainEvent in new AggregateScenario<Aggregate>(aggregate).PendingEvents)
                graph.Apply(domainEvent);
        return graph.Materialize().Where(grant => grant.MemberId == memberId)
            .Select(grant => grant.Permission).Order(StringComparer.Ordinal).ToArray();
    }

    static Uuid Id(string value) => Uuid.Parse(value, CultureInfo.InvariantCulture);
}
