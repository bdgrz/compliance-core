using System.Security.Claims;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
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
using Badger.Features.TechnologyInventory.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SourceUse.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.TechnologyInventory.Authorizers;
using Badger.Features.TechnologyInventory.Queries;
using Badger.Features.TechnologyInventory.Commands;
namespace Badger.Tests.Features.TechnologyInventory.Tests;

public sealed class TechnologyInventoryAuthorizerTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRequireCurrentOrganizationLeadGivenInformationAssetClassification(bool lead)
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var user = Uuid.CreateVersion4();
        var roles = new OrganizationRoles(lead);
        var authorizer = new TechnologyInventoryAuthorizer(new FixedMembershipDirectory(true), new ActiveTenant(),
            new RecordingPermissionAuthorizer(true), rolePermissions: roles);
        var request = new ClassifyInformationAsset(Uuid.CreateVersion4(), tenant, Uuid.CreateVersion4(), 1, "restricted");

        // Act
        var result = await authorizer.AuthorizeAsync(new RequestContext<ITechnologyInventoryRequest>(request,
            BdgrzActor(user)), CancellationToken.None);

        // Assert
        Assert.Equal(lead, result.IsSuccess);
        Assert.Equal(BuiltInRbac.ComplianceManagementRoleId(tenant), roles.RoleId);
        Assert.Equal(RbacPermissions.TechnologyInventoryManage, roles.Permission);
    }

    sealed class OrganizationRoles(bool allowed) : IAccessGrantRolePermissionAuthorizer
    {
        public Uuid RoleId { get; private set; }
        public string? Permission { get; private set; }

        public ValueTask<bool> IsAllowedAsOrganizationRoleAsync(Uuid tenantId, Uuid userId, Uuid memberId,
            Uuid roleId, string permission, CancellationToken ct = default)
        {
            RoleId = roleId;
            Permission = permission;
            Assert.Equal(RbacIds.Member(tenantId, userId), memberId);
            return ValueTask.FromResult(allowed);
        }

        public ValueTask<bool> IsAllowedAsRoleAsync(Uuid tenantId, Uuid userId, Uuid memberId, Uuid programId,
            Uuid roleId, string permission, CancellationToken ct = default) => ValueTask.FromResult(false);
    }

    [Fact]
    public async Task ShouldRequireTechnologyInventoryPermissionGivenActiveTenantMember()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var permissions = new RecordingPermissionAuthorizer(true);
        var authorizer = new TechnologyInventoryAuthorizer(
            new FixedMembershipDirectory(true), new ActiveTenant(), permissions);
        var context = new RequestContext<ITechnologyInventoryRequest>(
            new ListTechnologyComponents(tenantId), BdgrzActor(userId));

        // Act
        var result = await authorizer.AuthorizeAsync(context, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("technology_inventory.manage", Assert.Single(permissions.Permissions));
        Assert.Equal(RbacIds.Member(tenantId, userId), Assert.Single(permissions.MemberIds));
    }

    [Fact]
    public async Task ShouldAllowOnlyAssetAndFlowReadsGivenScopedInventoryCapability()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var resourceId = Uuid.CreateVersion4();
        var scoped = new ScopedInventoryPermission();
        var authorizer = new TechnologyInventoryAuthorizer(new FixedMembershipDirectory(true),
            new ActiveTenant(), new RecordingPermissionAuthorizer(false), scoped);
        ITechnologyInventoryRequest[] requests =
        [
            new GetInformationAsset(tenantId, resourceId),
            new ListInformationAssets(tenantId),
            new ListInformationAssetRevisions(tenantId, resourceId),
            new ListInformationAssetBoundaryReferences(tenantId, resourceId),
            new PreviewInformationAssetChange(tenantId, resourceId, 1),
            new GetDataFlow(tenantId, resourceId),
            new ListDataFlows(tenantId),
            new ListDataFlowRevisions(tenantId, resourceId),
        ];

        // Act
        var results = new List<Result>();
        foreach (var request in requests)
            results.Add(await authorizer.AuthorizeAsync(new RequestContext<ITechnologyInventoryRequest>(
                request, BdgrzActor(userId)), CancellationToken.None));

        // Assert
        Assert.All(results, result => Assert.True(result.IsSuccess));
        Assert.Equal(requests.Length, scoped.CallCount);
    }

    sealed class ScopedInventoryPermission : IAccessGrantScopePermissionAuthorizer
    {
        public int CallCount { get; private set; }

        public ValueTask<bool> IsAllowedAtAnyTechnologyInventoryScopeAsync(Uuid tenantId, Uuid userId,
            Uuid memberId, string permission, CancellationToken ct = default)
        {
            CallCount++;
            Assert.Equal(RbacPermissions.TechnologyInventoryManage, permission);
            return ValueTask.FromResult(true);
        }

        public ValueTask<bool> IsAllowedAtAnyScopeAsync(Uuid tenantId, Uuid userId, Uuid memberId,
            IReadOnlyCollection<AccessGrantScope> scopes, string permission,
            CancellationToken ct = default) => ValueTask.FromResult(false);

        public ValueTask<bool> IsAllowedAtAnyApplicationInventoryScopeAsync(Uuid tenantId,
            Uuid userId, Uuid memberId, string permission, CancellationToken ct = default) =>
            ValueTask.FromResult(false);
    }

    static ClaimsPrincipal BdgrzActor(Uuid userId) => new(new ClaimsIdentity(
        [new Claim("iss", "bdgrz"), new Claim("sub", userId.ToString())], "BdgrzSession"));
}
