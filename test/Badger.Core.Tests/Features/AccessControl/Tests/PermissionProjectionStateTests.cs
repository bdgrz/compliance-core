using System.Text.Json;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Projections;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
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
using Badger.Features.AccessControl.Events;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.Features.AccessControl.Tests;

/// <summary>
///     Regression coverage for a real bug: <see cref="PermissionProjectionState" /> previously keyed
///     <c>RolePermissions</c> by <see cref="Uuid" /> (a <c>Dictionary&lt;Uuid, HashSet&lt;string&gt;&gt;</c>),
///     which System.Text.Json's source-generated <c>UuidJsonConverter</c> cannot serialize as a
///     dictionary key. Every real write to <c>FitzPermissionProjection</c> against a live Fitz
///     broker threw mid-transaction, so no permission grant was ever durably written — every
///     tenant-scoped request was silently forbidden. Fixed by matching the edge-record pattern its
///     siblings (<c>TeamMembers</c>, <c>TeamRoles</c>) already used instead of a dictionary:
///     <c>RolePermissions</c> is now a flat <c>HashSet&lt;RolePermissionEdge&gt;</c>.
///     <see cref="Cntryl.Fitz.Testing.InMemoryKvClient" />-backed tests never exercise real
///     <see cref="JsonSerializer" /> round-trips, so nothing caught this until a manual end-to-end
///     run against a real broker did.
/// </summary>
public sealed class PermissionProjectionStateTests
{
    [Fact]
    public void ShouldAdvanceProjectionRevisionGivenAppliedAccessEvents()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var state = new PermissionProjectionState();
        var memberId = Uuid.CreateVersion4();
        var roleId = BuiltInRbac.ViewerRoleId(tenantId);

        // Act
        state.Apply(MemberFacts.Registered(tenantId, memberId, Uuid.CreateVersion4()));
        state.Apply(RbacFacts.RoleDefinedFact(tenantId, roleId, BuiltInRbac.ViewerRoleName));
        state.Apply(RbacFacts.RoleRenamedFact(tenantId, roleId, "Read only"));

        // Assert
        Assert.Equal(3, state.Revision);
        var restored = JsonSerializer.Deserialize(JsonSerializer.SerializeToUtf8Bytes(state,
            ComplianceCoreJsonContext.Default.PermissionProjectionState),
            ComplianceCoreJsonContext.Default.PermissionProjectionState);
        Assert.NotNull(restored);
        Assert.Equal(state.Revision, restored.Revision);
    }

    [Fact]
    public void ShouldRoundTripGivenRealJsonSerialization()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var memberId = Uuid.CreateVersion4();
        var teamId = Uuid.CreateVersion4();
        var roleId = BuiltInRbac.ComplianceManagementRoleId(tenantId);
        var state = new PermissionProjectionState();
        state.Apply(MemberFacts.Registered(tenantId, memberId, Uuid.CreateVersion4()));
        state.Apply(RbacFacts.TeamDefinedFact(tenantId, teamId, "Reviewers"));
        state.Apply(TeamMemberFacts.Assigned(tenantId, teamId, memberId));
        state.Apply(RbacFacts.RoleDefinedFact(tenantId, roleId, "Reviewer"));
        state.Apply(RbacPermissionFacts.Assigned(tenantId, roleId, "tenant:access"));
        state.Apply(RbacTeamRoleFacts.Assigned(tenantId, teamId, roleId));

        var json = JsonSerializer.SerializeToUtf8Bytes(state, ComplianceCoreJsonContext.Default.PermissionProjectionState);

        // Act
        var restored = JsonSerializer.Deserialize(json, ComplianceCoreJsonContext.Default.PermissionProjectionState);

        // Assert
        Assert.NotNull(restored);
        var grant = Assert.Single(restored.Materialize());
        Assert.Equal(memberId, grant.MemberId);
        Assert.Equal("tenant:access", grant.Permission);
    }

    [Fact]
    public void ShouldMaterializePermissionGivenActiveMemberAssignedRole()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var memberId = Uuid.CreateVersion4();
        var teamId = Uuid.CreateVersion4();
        var roleId = BuiltInRbac.ComplianceManagementRoleId(tenantId);
        var state = new PermissionProjectionState();
        state.Apply(MemberFacts.Registered(tenantId, memberId, Uuid.CreateVersion4()));
        state.Apply(RbacFacts.TeamDefinedFact(tenantId, teamId, "Reviewers"));
        state.Apply(TeamMemberFacts.Assigned(tenantId, teamId, memberId));
        state.Apply(RbacFacts.RoleDefinedFact(tenantId, roleId, "Reviewer"));
        state.Apply(RbacPermissionFacts.Assigned(tenantId, roleId, "tenant:access"));

        // Act
        state.Apply(RbacTeamRoleFacts.Assigned(tenantId, teamId, roleId));

        // Assert
        var grant = Assert.Single(state.Materialize());

        Assert.Equal(memberId, grant.MemberId);
        Assert.Equal("tenant:access", grant.Permission);
    }

    [Fact]
    public void ShouldNotMaterializePermissionGivenFirmStaffTeamAssignment()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var memberId = Uuid.CreateVersion4();
        var teamId = Uuid.CreateVersion4();
        var roleId = BuiltInRbac.ComplianceManagementRoleId(tenantId);
        var state = new PermissionProjectionState();
        state.Apply(MemberFacts.Registered(tenantId, memberId, Uuid.CreateVersion4(), "firm_staff"));
        state.Apply(RbacFacts.TeamDefinedFact(tenantId, teamId, "Administrators"));
        state.Apply(RbacFacts.RoleDefinedFact(tenantId, roleId, "Tenant Administration"));
        state.Apply(RbacTeamRoleFacts.Assigned(tenantId, teamId, roleId));
        state.Apply(RbacPermissionFacts.Assigned(tenantId, roleId, RbacPermissions.TenantAccess));

        // Act
        state.Apply(TeamMemberFacts.Assigned(tenantId, teamId, memberId));

        // Assert
        Assert.Empty(state.Materialize());
        Assert.Empty(state.Explain(memberId));
    }

    [Fact]
    public void ShouldMaterializeCustomRoleGivenExistingTeamAssignment()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var memberId = Uuid.CreateVersion4();
        var teamId = Uuid.CreateVersion4();
        var legacyRoleId = Uuid.CreateVersion4();
        var state = new PermissionProjectionState();
        state.Apply(MemberFacts.Registered(tenantId, memberId, Uuid.CreateVersion4()));
        state.Apply(RbacFacts.TeamDefinedFact(tenantId, teamId, "Administrators"));
        state.Apply(TeamMemberFacts.Assigned(tenantId, teamId, memberId));
        state.Apply(RbacFacts.RoleDefinedFact(tenantId, legacyRoleId, "Legacy custom administrator"));
        state.Apply(RbacPermissionFacts.Assigned(tenantId, legacyRoleId, RbacPermissions.TenantRbacManage));
        state.Apply(RbacTeamRoleFacts.Assigned(tenantId, teamId, legacyRoleId));

        // Act
        var grants = state.Materialize();
        var paths = state.Explain(memberId);

        // Assert
        Assert.Equal(new PermissionGrant(memberId, RbacPermissions.TenantRbacManage), Assert.Single(grants));
        Assert.Contains(paths, path => path.RoleId == legacyRoleId);
    }

    [Fact]
    public void ShouldRevokeAndRestorePermissionGivenMemberSuspensionAndReinstatement()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var memberId = RbacIds.Member(tenantId, userId);
        var actorMemberId = Uuid.CreateVersion4();
        var teamId = BuiltInRbac.AdministratorsTeamId(tenantId);
        var roleId = BuiltInRbac.TenantAdministrationRoleId(tenantId);
        var at = DateTimeOffset.UtcNow;
        var state = new PermissionProjectionState();
        state.Apply(MemberFacts.Registered(tenantId, memberId, userId));
        state.Apply(RbacFacts.TeamDefinedFact(tenantId, teamId, "Administrators"));
        state.Apply(TeamMemberFacts.Assigned(tenantId, teamId, memberId));
        state.Apply(RbacFacts.RoleDefinedFact(tenantId, roleId, "Tenant Administration"));
        state.Apply(RbacTeamRoleFacts.Assigned(tenantId, teamId, roleId));
        state.Apply(RbacPermissionFacts.Assigned(tenantId, roleId, RbacPermissions.TenantAccess));

        // Act
        state.Apply(MemberFacts.Suspended(tenantId, memberId, userId, actorMemberId,
            "Alex Admin", at, "Employment ended."));
        var grantsWhileSuspended = state.Materialize();
        state.Apply(MemberFacts.Reinstated(tenantId, memberId, userId, "client_personnel",
            actorMemberId, "Alex Admin", at.AddHours(1)));
        var grantsAfterReinstatement = state.Materialize();

        // Assert
        Assert.Empty(grantsWhileSuspended);
        Assert.Collection(grantsAfterReinstatement, grant =>
        {
            Assert.Equal(memberId, grant.MemberId);
            Assert.Equal(RbacPermissions.TenantAccess, grant.Permission);
        });
    }

    [Fact]
    public void ShouldNotRestoreOldTeamPermissionGivenFreshMembershipEpisode()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var memberId = RbacIds.Member(tenantId, userId);
        var teamId = Uuid.CreateVersion4();
        var roleId = BuiltInRbac.ComplianceManagementRoleId(tenantId);
        var actorMemberId = Uuid.CreateVersion4();
        var oldEpisodeId = Uuid.CreateVersion4();
        var newEpisodeId = Uuid.CreateVersion4();
        var at = DateTimeOffset.UtcNow;
        var state = new PermissionProjectionState();
        state.Apply(MemberFacts.Registered(tenantId, memberId, userId,
            membershipEpisodeId: oldEpisodeId));
        state.Apply(RbacFacts.TeamDefinedFact(tenantId, teamId, "Reviewers"));
        state.Apply(TeamMemberFacts.Assigned(tenantId, teamId, memberId, oldEpisodeId));
        state.Apply(RbacFacts.RoleDefinedFact(tenantId, roleId, "Reviewer"));
        state.Apply(RbacTeamRoleFacts.Assigned(tenantId, teamId, roleId));
        state.Apply(RbacPermissionFacts.Assigned(tenantId, roleId, "program:read"));

        // Act
        state.Apply(MemberFacts.Deprovisioned(tenantId, memberId, userId, actorMemberId,
            "Alex Admin", at, "Access is no longer required.", oldEpisodeId));
        state.Apply(MemberFacts.Registered(tenantId, memberId, userId,
            membershipEpisodeId: newEpisodeId));
        // A team assignment that was already in flight can project after the fresh invitation.
        state.Apply(TeamMemberFacts.Assigned(tenantId, teamId, memberId, oldEpisodeId));

        // Assert
        Assert.Empty(state.Materialize());
        Assert.Empty(state.Explain(memberId));
    }

    [Fact]
    public void ShouldRemovePermissionGivenTeamMemberRemoval()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var memberId = Uuid.CreateVersion4();
        var teamId = Uuid.CreateVersion4();
        var roleId = BuiltInRbac.ComplianceManagementRoleId(tenantId);
        var state = new PermissionProjectionState();
        state.Apply(MemberFacts.Registered(tenantId, memberId, Uuid.CreateVersion4()));
        state.Apply(RbacFacts.TeamDefinedFact(tenantId, teamId, "Reviewers"));
        state.Apply(TeamMemberFacts.Assigned(tenantId, teamId, memberId));
        state.Apply(RbacFacts.RoleDefinedFact(tenantId, roleId, "Reviewer"));
        state.Apply(RbacPermissionFacts.Assigned(tenantId, roleId, "tenant:access"));
        state.Apply(RbacTeamRoleFacts.Assigned(tenantId, teamId, roleId));

        // Act
        state.Apply(TeamMemberFacts.Removed(tenantId, teamId, memberId, Uuid.Empty, Uuid.CreateVersion4()));

        // Assert
        Assert.Empty(state.Materialize());
    }

    [Fact]
    public void ShouldExplainCurrentRolePathGivenPermissionChanges()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var memberId = Uuid.CreateVersion4();
        var teamId = Uuid.CreateVersion4();
        var roleId = BuiltInRbac.ComplianceManagementRoleId(tenantId);
        var state = new PermissionProjectionState();
        state.Apply(MemberFacts.Registered(tenantId, memberId, Uuid.CreateVersion4()));
        state.Apply(RbacFacts.TeamDefinedFact(tenantId, teamId, "Reviewers"));
        state.Apply(RbacFacts.RoleDefinedFact(tenantId, roleId, "Reviewer"));
        state.Apply(TeamMemberFacts.Assigned(tenantId, teamId, memberId));
        state.Apply(RbacTeamRoleFacts.Assigned(tenantId, teamId, roleId));
        state.Apply(RbacPermissionFacts.Assigned(tenantId, roleId, "tenant.access"));
        state.Apply(RbacPermissionFacts.Assigned(tenantId, roleId, "program.manage"));

        // Act
        var before = Assert.Single(state.Explain(memberId));
        state.Apply(RbacPermissionFacts.Removed(tenantId, roleId, "program.manage"));
        var after = Assert.Single(state.Explain(memberId));
        state.Apply(TeamMemberFacts.Removed(tenantId, teamId, memberId, Uuid.Empty, Uuid.CreateVersion4()));

        // Assert
        Assert.Equal(teamId, before.TeamId);
        Assert.Equal(roleId, before.RoleId);
        Assert.Equal(["program.manage", "tenant.access"], before.Permissions);
        Assert.Equal(["tenant.access"], after.Permissions);
        Assert.Empty(state.Explain(memberId));
        Assert.Empty(state.Explain(Uuid.CreateVersion4()));
    }
}
