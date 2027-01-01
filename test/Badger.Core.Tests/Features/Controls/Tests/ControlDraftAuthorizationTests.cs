using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Commands;
using Badger.Features.AdvisorCollaboration.Queries;
using Badger.Features.Applications.Queries;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Queries;
using Badger.Features.Controls.Handlers;
using Badger.Features.Controls.Queries;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Authorizers;
using Badger.Features.Programs.Commands;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Queries;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Retention.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
namespace Badger.Tests.Features.Controls.Tests;

public sealed class ControlDraftAuthorizationTests
{
    [Fact]
    public async Task ShouldUseProgramGrantInsteadOfTenantPermissionGivenScopedRequest()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var permissions = new RecordingPermissionAuthorizer(allowed: true);
        var scoped = new RecordingAccessGrantPermissionAuthorizer(allowed: false);
        var authorizer = new ProgramManagementAuthorizer(new FixedMembershipDirectory(true),
            new ActiveTenant(), scoped, ProgramManagementServices.ResourceScopes());
        var context = new RequestContext<IProgramManagementRequest>(
            new GetControlDraft(tenantId, programId, Uuid.CreateVersion4()),
            ProgramManagementServices.Actor(Uuid.CreateVersion4()));

        // Act
        var result = await authorizer.AuthorizeAsync(context, CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, Assert.IsType<RequestError>(result.Error).Kind);
        Assert.Empty(permissions.Permissions);
        Assert.Equal(programId, scoped.ProgramId);
        Assert.Equal(RbacPermissions.ProgramManage, scoped.Permission);
    }

    [Theory]
    [InlineData("create", "compliance_lead", true)]
    [InlineData("create", "ceo", false)]
    [InlineData("revise", "compliance_lead", true)]
    [InlineData("revise", "ciso", false)]
    [InlineData("ready", "compliance_lead", true)]
    [InlineData("ready", null, false)]
    [InlineData("preview", "compliance_lead", true)]
    [InlineData("preview", "ceo", false)]
    public async Task ShouldRequireComplianceLeadGivenAdvisorHandoffMutation(string operation,
        string? role, bool allowed)
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var scoped = new RecordingAccessGrantPermissionAuthorizer(allowed);
        var userId = Uuid.CreateVersion4();
        var roleAllowsHandoff = role == BuiltInRbac.ComplianceLeadRole;
        Assert.Equal(allowed, roleAllowsHandoff);
        var authority = new FixedAccessGrantRolePermissionAuthorizer(roleAllowsHandoff);
        var authorizer = new ProgramManagementAuthorizer(new FixedMembershipDirectory(true),
            new ActiveTenant(), scoped, ProgramManagementServices.ResourceScopes(),
            rolePermissions: authority);
        IProgramManagementRequest request = operation switch
        {
            "create" => new CreateAdvisorHandoff(tenantId, programId, Uuid.CreateVersion4(),
                [new(Uuid.CreateVersion4(), Uuid.CreateVersion4())], "Readiness review",
                new DateOnly(2026, 12, 31)),
            "revise" => new ReviseAdvisorHandoffSelection(Uuid.CreateVersion4(), tenantId, programId,
                Uuid.CreateVersion4(), 1,
                [new(Uuid.CreateVersion4(), Uuid.CreateVersion4())], "Updated selection"),
            "ready" => new MarkAdvisorHandoffReadyForReview(Uuid.CreateVersion4(), tenantId, programId,
                Uuid.CreateVersion4(), 1),
            "preview" => new PreviewAdvisorHandoff(tenantId, programId,
                Uuid.CreateVersion4()),
            _ => throw new InvalidOperationException()
        };

        // Act
        var result = await authorizer.AuthorizeAsync(new RequestContext<IProgramManagementRequest>(
            request, ProgramManagementServices.Actor(userId)),
            CancellationToken.None);

        // Assert
        Assert.Equal(allowed, result.IsSuccess);
        if (!allowed)
            Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
        Assert.Equal(tenantId, authority.TenantId);
        Assert.Equal(programId, authority.ProgramId);
        Assert.Equal(userId, authority.UserId);
        Assert.Equal(RbacIds.Member(tenantId, userId), authority.MemberId);
        Assert.Equal(BuiltInRbac.ComplianceManagementRoleId(tenantId), authority.RoleId);
        Assert.Equal(RbacPermissions.ProgramManage, authority.Permission);
    }

    sealed class FixedAccessGrantRolePermissionAuthorizer(bool allowed)
        : IAccessGrantRolePermissionAuthorizer
    {
        public Uuid TenantId { get; private set; }
        public Uuid ProgramId { get; private set; }
        public Uuid UserId { get; private set; }
        public Uuid MemberId { get; private set; }
        public Uuid RoleId { get; private set; }
        public string? Permission { get; private set; }

        public ValueTask<bool> IsAllowedAsRoleAsync(Uuid tenantId, Uuid userId, Uuid memberId,
            Uuid programId, Uuid roleId, string permission, CancellationToken ct = default)
        {
            TenantId = tenantId;
            ProgramId = programId;
            UserId = userId;
            MemberId = memberId;
            RoleId = roleId;
            Permission = permission;
            return ValueTask.FromResult(allowed);
        }
    }

    [Fact]
    public async Task ShouldUseProgramReadGrantGivenProgramReadRequest()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var scoped = new RecordingAccessGrantPermissionAuthorizer(allowed: true);
        var authorizer = new ProgramManagementAuthorizer(new FixedMembershipDirectory(true),
            new ActiveTenant(), scoped,
            ProgramManagementServices.ResourceScopes());
        var context = new RequestContext<IProgramManagementRequest>(new GetProgram(tenantId, programId),
            ProgramManagementServices.Actor(Uuid.CreateVersion4()));

        // Act
        var result = await authorizer.AuthorizeAsync(context, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(programId, scoped.ProgramId);
        Assert.Equal("tenant.access", scoped.Permission);
    }

    [Fact]
    public async Task ShouldHideMissingProgramGivenExplicitProgramReadRequest()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var scoped = new RecordingAccessGrantPermissionAuthorizer(allowed: true);
        var authorizer = new ProgramManagementAuthorizer(new FixedMembershipDirectory(true),
            new ActiveTenant(), scoped, new MissingProgramScopeResolver());
        var context = new RequestContext<IProgramManagementRequest>(
            new GetProgram(tenantId, Uuid.CreateVersion4()),
            ProgramManagementServices.Actor(Uuid.CreateVersion4()));

        // Act
        var result = await authorizer.AuthorizeAsync(context, CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, Assert.IsType<RequestError>(result.Error).Kind);
    }

    [Fact]
    public async Task ShouldUseProgramReadGrantGivenProgramClientServiceList()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var scoped = new RecordingAccessGrantPermissionAuthorizer(allowed: true);
        var authorizer = new ProgramManagementAuthorizer(new FixedMembershipDirectory(true),
            new ActiveTenant(), scoped,
            ProgramManagementServices.ResourceScopes());
        var context = new RequestContext<IProgramManagementRequest>(
            new ListProgramClientServices(tenantId, programId),
            ProgramManagementServices.Actor(Uuid.CreateVersion4()));

        // Act
        var result = await authorizer.AuthorizeAsync(context, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(programId, scoped.ProgramId);
        Assert.Equal("tenant.access", scoped.Permission);
    }

    [Fact]
    public async Task ShouldAllowProgramDiscoveryGivenScopedReadGrant()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var permissions = new RecordingPermissionAuthorizer(allowed: false);
        var scoped = new RecordingAccessGrantPermissionAuthorizer(allowed: true,
            allowedProgramId: programId);
        var authorizer = new ProgramManagementAuthorizer(new FixedMembershipDirectory(true),
            new ActiveTenant(), scoped, ProgramManagementServices.ResourceScopes());
        var context = new RequestContext<IProgramManagementRequest>(new ListPrograms(tenantId),
            ProgramManagementServices.Actor(Uuid.CreateVersion4()));

        // Act
        var result = await authorizer.AuthorizeAsync(context, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Contains(programId, scoped.ProgramIds);
        Assert.Empty(permissions.Permissions);
    }

    [Fact]
    public async Task ShouldAllowClientServiceDiscoveryGivenScopedReadGrant()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var permissions = new RecordingPermissionAuthorizer(allowed: false);
        var scoped = new RecordingAccessGrantPermissionAuthorizer(allowed: true,
            allowedProgramId: programId);
        var authorizer = new ProgramManagementAuthorizer(new FixedMembershipDirectory(true),
            new ActiveTenant(), scoped, ProgramManagementServices.ResourceScopes());
        var context = new RequestContext<IProgramManagementRequest>(new ListClientServices(tenantId),
            ProgramManagementServices.Actor(Uuid.CreateVersion4()));

        // Act
        var result = await authorizer.AuthorizeAsync(context, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Contains(programId, scoped.ProgramIds);
        Assert.Equal("tenant.access", scoped.Permission);
        Assert.Empty(permissions.Permissions);
    }

    [Fact]
    public async Task ShouldRequireOrganizationWideGrantGivenProgramCreation()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var permissions = new RecordingPermissionAuthorizer(allowed: false);
        var scoped = new RecordingAccessGrantPermissionAuthorizer(allowed: true,
            organizationWide: true);
        var authorizer = new ProgramManagementAuthorizer(new FixedMembershipDirectory(true),
            new ActiveTenant(), scoped, ProgramManagementServices.ResourceScopes());
        var context = new RequestContext<IProgramManagementRequest>(
            new CreateProgram(Uuid.CreateVersion4(), tenantId, "Readiness", new ProgramPlan(null, null, null, null, null, null), Uuid.CreateVersion4()),
            ProgramManagementServices.Actor(Uuid.CreateVersion4()));

        // Act
        var result = await authorizer.AuthorizeAsync(context, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(RbacPermissions.ProgramManage, scoped.Permission);
        Assert.True(scoped.OrganizationWide);
        Assert.Empty(permissions.Permissions);
    }

    [Fact]
    public async Task ShouldRequireOrganizationWideReadGivenCrossProgramApplicationPreview()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var scoped = new RecordingAccessGrantPermissionAuthorizer(allowed: true,
            allowedProgramId: Uuid.CreateVersion4());
        var authorizer = new ProgramManagementAuthorizer(new FixedMembershipDirectory(true),
            new ActiveTenant(), scoped, ProgramManagementServices.ResourceScopes());
        var context = new RequestContext<IProgramManagementRequest>(
            new PreviewApplicationChange(tenantId, Uuid.CreateVersion4(), 1, "retire"),
            ProgramManagementServices.Actor(Uuid.CreateVersion4()));

        // Act
        var result = await authorizer.AuthorizeAsync(context, CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, Assert.IsType<RequestError>(result.Error).Kind);
        Assert.Equal("tenant.access", scoped.Permission);
        Assert.False(scoped.OrganizationWide);
    }

    [Fact]
    public async Task ShouldAllowApplicationPreviewGivenOrganizationWideReadGrant()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var scoped = new RecordingAccessGrantPermissionAuthorizer(allowed: true,
            organizationWide: true);
        var authorizer = new ProgramManagementAuthorizer(new FixedMembershipDirectory(true),
            new ActiveTenant(), scoped, ProgramManagementServices.ResourceScopes());
        var context = new RequestContext<IProgramManagementRequest>(
            new PreviewApplicationChange(tenantId, Uuid.CreateVersion4(), 1, "retire"),
            ProgramManagementServices.Actor(Uuid.CreateVersion4()));

        // Act
        var result = await authorizer.AuthorizeAsync(context, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("tenant.access", scoped.Permission);
        Assert.True(scoped.OrganizationWide);
    }

    [Fact]
    public async Task ShouldAuthorizeBoundaryReadGivenOwningProgramGrant()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var boundaryId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var permissions = new RecordingPermissionAuthorizer(allowed: false);
        var scoped = new RecordingAccessGrantPermissionAuthorizer(allowed: true);
        var authorizer = new ProgramManagementAuthorizer(new FixedMembershipDirectory(true),
            new ActiveTenant(), scoped,
            ProgramManagementServices.ResourceScopes(programId));
        var context = new RequestContext<IProgramManagementRequest>(
            new GetBoundary(tenantId, boundaryId), ProgramManagementServices.Actor(Uuid.CreateVersion4()));

        // Act
        var result = await authorizer.AuthorizeAsync(context, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(programId, scoped.ProgramId);
        Assert.Equal("tenant.access", scoped.Permission);
        Assert.Empty(permissions.Permissions);
    }

    [Fact]
    public async Task ShouldDenyDraftReadGivenTenantMemberWithoutProgramManage()
    {
        // Arrange
        var permissions = new RecordingPermissionAuthorizer(allowed: false);
        await using var provider = ProgramManagementServices.Build(permissions,
            portia => portia.AddRequestHandler<GetControlDraftHandler>());

        await RequestScenario.For(provider)
            .GivenActor(ProgramManagementServices.Actor(Uuid.CreateVersion4()))
            // Act
            .When(new GetControlDraft(Uuid.CreateVersion4(), Uuid.CreateVersion4(),
                Uuid.CreateVersion4()), TestContext.Current.CancellationToken)
            // Assert
            .ExpectDenied(RequestErrorKind.Forbidden)
            .ExpectNotHandled();
        Assert.Equal([RbacPermissions.ProgramManage], permissions.Permissions);
    }

    sealed class RecordingAccessGrantPermissionAuthorizer(bool allowed, Uuid? allowedProgramId = null,
        bool organizationWide = false)
        : IAccessGrantPermissionAuthorizer
    {
        public Uuid ProgramId { get; private set; }
        public string? Permission { get; private set; }
        public IReadOnlySet<Uuid> ProgramIds { get; private set; } = new HashSet<Uuid>();
        public bool OrganizationWide { get; private set; }

        public ValueTask<ProgramAccessVisibility> GetProgramVisibilityAsync(Uuid tenantId,
            Uuid userId, Uuid memberId, string permission, CancellationToken ct = default)
        {
            Permission = permission;
            var programIds = new HashSet<Uuid>();
            if (allowed && allowedProgramId is { } programId)
                programIds.Add(programId);
            ProgramIds = programIds;
            OrganizationWide = allowed && organizationWide;
            return ValueTask.FromResult(allowed
                ? new ProgramAccessVisibility(OrganizationWide, ProgramIds)
                : new ProgramAccessVisibility(false, new HashSet<Uuid>()));
        }

        public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId,
            Uuid programId, string permission, CancellationToken ct = default)
        {
            ProgramId = programId;
            Permission = permission;
            return ValueTask.FromResult(allowed);
        }
    }

    sealed class MissingProgramScopeResolver : IProgramResourceScopeResolver
    {
        public ValueTask<bool> IsTenantProgramAsync(Uuid tenantId, Uuid programId,
            CancellationToken ct = default) => ValueTask.FromResult(false);

        public ValueTask<Uuid?> ResolveProgramIdAsync(Uuid tenantId, IProgramResourceRequest request,
            CancellationToken ct = default) => ValueTask.FromResult<Uuid?>(null);

        public ValueTask<bool> IsTenantApplicationAsync(Uuid tenantId, Uuid applicationId,
            CancellationToken ct = default) => ValueTask.FromResult(false);
    }
}
