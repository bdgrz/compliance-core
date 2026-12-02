using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Bdgrz.Compliance.Tests.Testing;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.AccessControl.Rules;
using Bdgrz.Compliance.Features.AccessControl.Services;
using Bdgrz.Compliance.Features.Applications.Readers;
using Bdgrz.Compliance.Features.AuditPackages.Rules;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Programs.Rules;
using Bdgrz.Compliance.Features.Programs.Services;
using Bdgrz.Compliance.Features.Tenants.Processes;
using Bdgrz.Compliance.Tests.Features.AccessReviews.Tests;
using Bdgrz.Compliance.Tests.Features.Applications.Tests;
using Bdgrz.Compliance.Tests.Features.AuditPackages.Tests;
using Bdgrz.Compliance.Tests.Features.Boundaries.Tests;
using Bdgrz.Compliance.Tests.Features.Evaluations.Tests;
using Bdgrz.Compliance.Tests.Features.Examinations.Tests;
using Bdgrz.Compliance.Tests.Features.Programs.Tests;
using Bdgrz.Compliance.Tests.Features.Providers.Tests;
using Bdgrz.Compliance.Tests.Features.Risks.Tests;
using Bdgrz.Compliance.Tests.Features.TechnologyInventory.Tests;
using Bdgrz.Compliance.Tests.Features.Tenants.Tests;
using Bdgrz.Compliance.Tests.Features.Work.Tests;
using Bdgrz.Compliance.Features.AccessControl.Aggregates;
using Bdgrz.Compliance.Features.AccessControl.Readers;
using Bdgrz.Compliance.Features.Applications.Aggregates;
using Bdgrz.Compliance.Features.Applications.Events;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.Programs.Aggregates;
using Bdgrz.Compliance.Features.Programs.Models;
using Bdgrz.Compliance.Features.Programs.Readers;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
using Bdgrz.Compliance.Features.TechnologyInventory.Aggregates;
using Bdgrz.Compliance.Features.TechnologyInventory.Models;
using Bdgrz.Compliance.Features.Tenants.Models;
using Bdgrz.Compliance.Features.Tenants.Readers;
using Bdgrz.Compliance.Tests;
namespace Bdgrz.Compliance.Tests.Features.AccessControl.Tests;

public sealed class AccessGrantProposalValidatorTests
{
    [Fact]
    public async Task ShouldRejectFirmStaffGivenDirectMemberGrant()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var roleId = Uuid.CreateVersion4();
        var validator = Validator(tenantId, roleId, userId, "firm_staff");

        // Act
        var result = await validator.ValidateAsync(tenantId, Proposal(
            tenantId, roleId, new AccessGrantPrincipal(AccessGrantPrincipalKind.Member,
                RbacIds.Member(tenantId, userId))), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Forbidden, result.Error.Kind);
    }

    [Fact]
    public async Task ShouldRejectDeprovisionedMemberGivenDirectGrant()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var roleId = Uuid.CreateVersion4();
        var validator = new AccessGrantProposalValidator(
            new MembershipReader(userId, tenantId, "client_personnel", isDeprovisioned: true),
            new TeamDirectory(), new RoleDirectory(roleId), ResourceScopes(tenantId),
            new SourceReader());

        // Act
        var result = await validator.ValidateAsync(tenantId, Proposal(tenantId, roleId,
            new AccessGrantPrincipal(AccessGrantPrincipalKind.Member,
                RbacIds.Member(tenantId, userId))), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, Assert.IsType<RequestError>(result.Error).Kind);
    }

    [Fact]
    public async Task ShouldAllowOrganizationMemberGivenKnownRoleAndProgramScope()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var roleId = Uuid.CreateVersion4();
        var validator = Validator(tenantId, roleId, userId, "client_personnel");

        // Act
        var result = await validator.ValidateAsync(tenantId, Proposal(tenantId, roleId,
            new AccessGrantPrincipal(AccessGrantPrincipalKind.Member, RbacIds.Member(tenantId, userId)),
            new AccessGrantScope(AccessGrantScopeKind.Program, Uuid.CreateVersion4())), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task ShouldAllowGuestGivenTimeLimitedViewerProgramGrant()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var roleId = BuiltInRbac.ViewerRoleId(tenantId);
        var programId = Uuid.CreateVersion4();
        var validator = Validator(tenantId, roleId, userId, "guest");

        // Act
        var result = await validator.ValidateAsync(tenantId, Proposal(tenantId, roleId,
            new AccessGrantPrincipal(AccessGrantPrincipalKind.Member,
                RbacIds.Member(tenantId, userId)),
            new AccessGrantScope(AccessGrantScopeKind.Program, programId),
            DateTimeOffset.UtcNow.AddDays(30)), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task ShouldRejectGuestGrantPastMembershipEndGivenViewerRole()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var roleId = BuiltInRbac.ViewerRoleId(tenantId);
        var programId = Uuid.CreateVersion4();
        var expiresOn = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30);
        var validator = Validator(tenantId, roleId, userId, "guest",
            guestExpiresOn: expiresOn);
        var membershipEnd = new DateTimeOffset(expiresOn.AddDays(1).ToDateTime(TimeOnly.MinValue,
            DateTimeKind.Utc));

        // Act
        var result = await validator.ValidateAsync(tenantId, Proposal(tenantId, roleId,
            new AccessGrantPrincipal(AccessGrantPrincipalKind.Member,
                RbacIds.Member(tenantId, userId)),
            new AccessGrantScope(AccessGrantScopeKind.Program, programId),
            membershipEnd.AddTicks(1)), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, Assert.IsType<RequestError>(result.Error).Kind);
    }

    [Theory]
    [InlineData(false, AccessGrantScopeKind.Program)]
    [InlineData(true, AccessGrantScopeKind.Program)]
    [InlineData(false, AccessGrantScopeKind.Organization)]
    public async Task ShouldRejectGuestGivenUnboundedOrElevatedGrant(
        bool elevatedRole, AccessGrantScopeKind scopeKind)
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var roleId = elevatedRole
            ? BuiltInRbac.ComplianceManagementRoleId(tenantId)
            : BuiltInRbac.ViewerRoleId(tenantId);
        var scopeId = scopeKind == AccessGrantScopeKind.Organization
            ? tenantId
            : Uuid.CreateVersion4();
        var validator = Validator(tenantId, roleId, userId, "guest");

        // Act
        var result = await validator.ValidateAsync(tenantId, Proposal(tenantId, roleId,
            new AccessGrantPrincipal(AccessGrantPrincipalKind.Member,
                RbacIds.Member(tenantId, userId)),
            new AccessGrantScope(scopeKind, scopeId),
            elevatedRole ? DateTimeOffset.UtcNow.AddDays(30) : null), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, Assert.IsType<RequestError>(result.Error).Kind);
    }

    [Fact]
    public async Task ShouldRejectProgramFromAnotherTenantGivenGrantProposal()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var roleId = Uuid.CreateVersion4();
        var otherTenantId = Uuid.CreateVersion4();
        var validator = Validator(tenantId, roleId, userId, "client_personnel", otherTenantId);

        // Act
        var result = await validator.ValidateAsync(tenantId, Proposal(tenantId, roleId,
            new AccessGrantPrincipal(AccessGrantPrincipalKind.Member, RbacIds.Member(tenantId, userId)),
            new AccessGrantScope(AccessGrantScopeKind.Program, Uuid.CreateVersion4())), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.NotFound, Assert.IsType<RequestError>(result.Error).Kind);
    }

    [Fact]
    public async Task ShouldAllowProgramGrantGivenSourceCommittedBeforeProjection()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var roleId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var programRules = new ProgramRules(tenantId, programId);
        Assert.Null(programRules.Create("Program", new ProgramPlan(null, null, null, null, null, null),
            Uuid.CreateVersion4(), "Admin", DateTimeOffset.UtcNow));
        await using var programNative = new ProgramNativeFixture();
        var program = await ProgramSeeds.OwnerAsync(programNative.Content, programRules);
        var validator = new AccessGrantProposalValidator(
            new MembershipReader(userId, tenantId, "client_personnel"), new TeamDirectory(),
            new RoleDirectory(roleId), ResourceScopes(tenantId, program, false),
            new SourceReader());

        // Act
        var result = await validator.ValidateAsync(tenantId, Proposal(tenantId, roleId,
            new AccessGrantPrincipal(AccessGrantPrincipalKind.Member,
                RbacIds.Member(tenantId, userId)),
            new AccessGrantScope(AccessGrantScopeKind.Program, programId)), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Theory]
    [InlineData(AccessGrantScopeKind.Application)]
    [InlineData(AccessGrantScopeKind.SystemInstance)]
    public async Task ShouldAllowExistingApplicationResourceScopeGivenRestrictedReadGrant(
        AccessGrantScopeKind scopeKind)
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var roleId = Uuid.CreateVersion4();
        var applicationId = Uuid.CreateVersion4();
        var instanceId = Uuid.CreateVersion4();
        var actorId = RbacIds.Member(tenantId, userId);
        var application = new DeclaredApplication(tenantId, applicationId);
        Assert.True(application.Declare("Payroll", "Run payroll", null, actorId,
            "Org Admin", DateTimeOffset.UtcNow, isRestricted: true).IsSuccess);
        var instance = new DeclaredSystemInstance(tenantId, instanceId);
        Assert.True(instance.Declare(applicationId, "Production", "production", null,
            "payroll-prod", actorId, "Org Admin", DateTimeOffset.UtcNow).IsSuccess);
        var scopeId = scopeKind == AccessGrantScopeKind.Application ? applicationId : instanceId;
        var validator = new AccessGrantProposalValidator(
            new MembershipReader(userId, tenantId, "client_personnel"), new TeamDirectory(),
            new RoleDirectory(roleId), ResourceScopes(tenantId),
            new ScopeSourceReader(application, instance));

        // Act
        var result = await validator.ValidateAsync(tenantId, Proposal(tenantId, roleId,
            new AccessGrantPrincipal(AccessGrantPrincipalKind.Member,
                RbacIds.Member(tenantId, userId)), new AccessGrantScope(scopeKind, scopeId)), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task ShouldAllowLegacySystemInstanceScopeGivenRestrictedReadGrant()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var roleId = Uuid.CreateVersion4();
        var applicationId = Uuid.CreateVersion4();
        var instanceId = Uuid.CreateVersion4();
        var actorId = RbacIds.Member(tenantId, userId);
        var now = DateTimeOffset.UtcNow;
        var application = new DeclaredApplication(tenantId, applicationId);
        Assert.True(application.Declare("Payroll", "Run payroll", null, actorId,
            "Org Admin", now, isRestricted: true).IsSuccess);
        var applicationDeclared = new ApplicationDeclared(tenantId, applicationId, "Payroll",
            "Run payroll", null, actorId, "Org Admin", now, ApplicationFacts.Application(tenantId, applicationId), null, IsRestricted: true);
        var declared = new SystemInstanceDeclared(tenantId, applicationId, instanceId, 2,
            "Production", "production", null, "payroll-prod", actorId, "Org Admin", now);
        var events = new InMemoryEventStore();
        await events.AppendAsync(new EventStreamAddress(tenantId.ToString(), "applications",
                applicationId.ToString()), 0, [DomainEventSeed.Attach(applicationDeclared, applicationId, 1),
                DomainEventSeed.Attach(declared, applicationId, 2)], TestContext.Current.CancellationToken);
        var directory = new FitzApplicationDirectory(new InMemoryKvClient());
        var checkpointIdentity = new CheckpointIdentity("ApplicationDirectoryV2",
            EventStreamPattern.ForPattern(tenantId.ToString()));
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(
                         checkpointIdentity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(applicationDeclared, TestContext.Current.CancellationToken);
            await directory.ApplyAsync(declared, TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        var validator = new AccessGrantProposalValidator(
            new MembershipReader(userId, tenantId, "client_personnel"), new TeamDirectory(),
            new RoleDirectory(roleId), ResourceScopes(tenantId), new ScopeSourceReader(application),
            directory, events);

        // Act
        var result = await validator.ValidateAsync(tenantId, Proposal(tenantId, roleId,
            new AccessGrantPrincipal(AccessGrantPrincipalKind.Member,
                RbacIds.Member(tenantId, userId)), new AccessGrantScope(
                AccessGrantScopeKind.SystemInstance, instanceId)), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Theory]
    [InlineData(TechnologyInventoryResourceTypes.InformationAsset)]
    [InlineData(TechnologyInventoryResourceTypes.DataFlow)]
    public async Task ShouldAllowExistingTechnologyInventoryRecordGivenExactSharedResourceScope(
        string resourceType)
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var roleId = Uuid.CreateVersion4();
        var resourceId = Uuid.CreateVersion4();
        var ownerId = Uuid.CreateVersion4();
        var source = new ScopeSourceReader();
        if (resourceType == TechnologyInventoryResourceTypes.InformationAsset)
        {
            var asset = new InformationAsset(tenantId, resourceId);
            Assert.True(asset.Record(new InformationAssetContent("Payroll", "restricted",
                "RET-1", ownerId, null, "active"),
                ActorReference.ForMember(Uuid.CreateVersion4(), "Admin"), DateTimeOffset.UtcNow)
                .IsSuccess);
            source = new ScopeSourceReader(asset: asset);
        }
        else
        {
            var flow = new DataFlow(tenantId, resourceId);
            Assert.True(flow.Record(new DataFlowContent("technology_component", Uuid.CreateVersion4(),
                "external_party", null, "Payroll provider", [Uuid.CreateVersion4()], "Payroll", true,
                true, null, new DateOnly(2026, 1, 1), ownerId, "active", "restricted"),
                ActorReference.ForMember(Uuid.CreateVersion4(), "Admin"), DateTimeOffset.UtcNow)
                .IsSuccess);
            source = new ScopeSourceReader(flow: flow);
        }
        var validator = new AccessGrantProposalValidator(
            new MembershipReader(userId, tenantId, "client_personnel"), new TeamDirectory(),
            new RoleDirectory(roleId), ResourceScopes(tenantId), source);

        // Act
        var result = await validator.ValidateAsync(tenantId, Proposal(tenantId, roleId,
            new AccessGrantPrincipal(AccessGrantPrincipalKind.Member,
                RbacIds.Member(tenantId, userId)), new AccessGrantScope(
                AccessGrantScopeKind.SharedResource, resourceId, resourceType)), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Theory]
    [InlineData(TechnologyInventoryResourceTypes.InformationAsset)]
    [InlineData(TechnologyInventoryResourceTypes.DataFlow)]
    public async Task ShouldRejectForeignTechnologyInventoryRecordGivenSharedResourceScope(
        string resourceType)
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var foreignTenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var roleId = Uuid.CreateVersion4();
        var resourceId = Uuid.CreateVersion4();
        var ownerId = Uuid.CreateVersion4();
        var source = new ScopeSourceReader();
        if (resourceType == TechnologyInventoryResourceTypes.InformationAsset)
        {
            var asset = new InformationAsset(foreignTenantId, resourceId);
            Assert.True(asset.Record(new InformationAssetContent("Payroll", "restricted",
                "RET-1", ownerId, null, "active"),
                ActorReference.ForMember(Uuid.CreateVersion4(), "Admin"), DateTimeOffset.UtcNow)
                .IsSuccess);
            source = new ScopeSourceReader(asset: asset);
        }
        else
        {
            var flow = new DataFlow(foreignTenantId, resourceId);
            Assert.True(flow.Record(new DataFlowContent("technology_component", Uuid.CreateVersion4(),
                "external_party", null, "Payroll provider", [Uuid.CreateVersion4()], "Payroll", true,
                true, null, new DateOnly(2026, 1, 1), ownerId, "active", "restricted"),
                ActorReference.ForMember(Uuid.CreateVersion4(), "Admin"), DateTimeOffset.UtcNow)
                .IsSuccess);
            source = new ScopeSourceReader(flow: flow);
        }
        var validator = new AccessGrantProposalValidator(
            new MembershipReader(userId, tenantId, "client_personnel"), new TeamDirectory(),
            new RoleDirectory(roleId), ResourceScopes(tenantId), source);

        // Act
        var result = await validator.ValidateAsync(tenantId, Proposal(tenantId, roleId,
            new AccessGrantPrincipal(AccessGrantPrincipalKind.Member,
                RbacIds.Member(tenantId, userId)), new AccessGrantScope(
                AccessGrantScopeKind.SharedResource, resourceId, resourceType)), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, Assert.IsType<RequestError>(result.Error).Kind);
    }

    [Fact]
    public async Task ShouldRejectMissingSystemInstanceGivenInstanceScopedGrant()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var roleId = Uuid.CreateVersion4();
        var application = new DeclaredApplication(tenantId, Uuid.CreateVersion4());
        Assert.True(application.Declare("Payroll", "Run payroll", null,
            RbacIds.Member(tenantId, userId), "Org Admin", DateTimeOffset.UtcNow).IsSuccess);
        var validator = new AccessGrantProposalValidator(
            new MembershipReader(userId, tenantId, "client_personnel"), new TeamDirectory(),
            new RoleDirectory(roleId), ResourceScopes(tenantId),
            new ScopeSourceReader(application));

        // Act
        var result = await validator.ValidateAsync(tenantId, Proposal(tenantId, roleId,
            new AccessGrantPrincipal(AccessGrantPrincipalKind.Member,
                RbacIds.Member(tenantId, userId)), new AccessGrantScope(
                AccessGrantScopeKind.SystemInstance, Uuid.CreateVersion4())), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, Assert.IsType<RequestError>(result.Error).Kind);
    }

    [Fact]
    public async Task ShouldRejectDeletedRoleGivenStaleRoleDirectory()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var roleId = Uuid.CreateVersion4();
        var validator = Validator(tenantId, roleId, userId, "client_personnel",
            roleDeleted: true);

        // Act
        var result = await validator.ValidateAsync(tenantId, Proposal(tenantId, roleId,
            new AccessGrantPrincipal(AccessGrantPrincipalKind.Member,
                RbacIds.Member(tenantId, userId))), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, Assert.IsType<RequestError>(result.Error).Kind);
    }

    [Fact]
    public async Task ShouldRejectDeletedTeamGivenStaleTeamDirectory()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var roleId = Uuid.CreateVersion4();
        var teamId = Uuid.CreateVersion4();
        var validator = Validator(tenantId, roleId, Uuid.CreateVersion4(),
            "client_personnel", teamDeleted: true);

        // Act
        var result = await validator.ValidateAsync(tenantId, Proposal(tenantId, roleId,
            new AccessGrantPrincipal(AccessGrantPrincipalKind.Team, teamId)), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, Assert.IsType<RequestError>(result.Error).Kind);
    }

    [Fact]
    public async Task ShouldRejectMismatchedRoleRecordGivenGrantProposal()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var roleId = Uuid.CreateVersion4();
        var validator = new AccessGrantProposalValidator(
            new MembershipReader(userId, tenantId, "client_personnel"), new TeamDirectory(),
            new RoleDirectory(roleId, Uuid.CreateVersion4()), ResourceScopes(tenantId),
            new SourceReader());

        // Act
        var result = await validator.ValidateAsync(tenantId, Proposal(tenantId, roleId,
            new AccessGrantPrincipal(AccessGrantPrincipalKind.Member,
                RbacIds.Member(tenantId, userId))), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, Assert.IsType<RequestError>(result.Error).Kind);
    }

    [Fact]
    public async Task ShouldRejectMismatchedTeamRecordGivenGrantProposal()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var roleId = Uuid.CreateVersion4();
        var teamId = Uuid.CreateVersion4();
        var validator = new AccessGrantProposalValidator(
            new MembershipReader(Uuid.CreateVersion4(), tenantId, "client_personnel"),
            new TeamDirectory(Uuid.CreateVersion4()), new RoleDirectory(roleId),
            ResourceScopes(tenantId), new SourceReader());

        // Act
        var result = await validator.ValidateAsync(tenantId, Proposal(tenantId, roleId,
            new AccessGrantPrincipal(AccessGrantPrincipalKind.Team, teamId)), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, Assert.IsType<RequestError>(result.Error).Kind);
    }

    [Fact]
    public async Task ShouldRejectForeignMembershipRowGivenGrantProposal()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var roleId = Uuid.CreateVersion4();
        var validator = new AccessGrantProposalValidator(
            new MembershipReader(userId, tenantId, "client_personnel", Uuid.CreateVersion4()),
            new TeamDirectory(), new RoleDirectory(roleId), ResourceScopes(tenantId),
            new SourceReader());

        // Act
        var result = await validator.ValidateAsync(tenantId, Proposal(tenantId, roleId,
            new AccessGrantPrincipal(AccessGrantPrincipalKind.Member,
                RbacIds.Member(tenantId, userId))), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, Assert.IsType<RequestError>(result.Error).Kind);
    }

    [Theory]
    [InlineData(AccessGrantScopeKind.Engagement)]
    [InlineData(AccessGrantScopeKind.SharedResource)]
    public async Task ShouldRejectUnsupportedScopeGivenGrantProposal(AccessGrantScopeKind scopeKind)
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var roleId = Uuid.CreateVersion4();
        var validator = Validator(tenantId, roleId, userId, "client_personnel");
        var resourceType = scopeKind == AccessGrantScopeKind.SharedResource ? "application" : null;

        // Act
        var result = await validator.ValidateAsync(tenantId, Proposal(tenantId, roleId,
            new AccessGrantPrincipal(AccessGrantPrincipalKind.Member,
                RbacIds.Member(tenantId, userId)),
            new AccessGrantScope(scopeKind, Uuid.CreateVersion4(), resourceType)), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Validation, result.Error.Kind);
    }

    static AccessGrantProposalValidator Validator(Uuid tenantId, Uuid roleId, Uuid userId,
        string affiliation, Uuid? programTenantId = null, bool roleDeleted = false,
        bool teamDeleted = false, DateOnly? guestExpiresOn = null)
    {
        Member? guestMember = null;
        if (affiliation == "guest")
        {
            guestMember = new Member(tenantId, userId);
            Assert.True(guestMember.Register("guest", guestExpiresOn ??
                DateOnly.FromDateTime(DateTime.UtcNow).AddDays(90), programIds: [Uuid.CreateVersion4()]).IsSuccess);
        }
        return new AccessGrantProposalValidator(
            new MembershipReader(userId, tenantId, affiliation),
            new TeamDirectory(), new RoleDirectory(roleId),
            ResourceScopes(programTenantId ?? tenantId),
            new SourceReader(roleDeleted: roleDeleted, teamDeleted: teamDeleted,
                member: guestMember));
    }

    static ProgramResourceScopeResolver ResourceScopes(Uuid programTenantId,
        ComplianceProgram? source = null, bool projected = true) =>
        new(new ProgramDirectory(programTenantId, projected),
            null!, null!, null!, new SourceReader(source));

    static AccessGrantProposal Proposal(Uuid tenantId, Uuid roleId, AccessGrantPrincipal principal,
        AccessGrantScope? scope = null, DateTimeOffset? effectiveUntil = null) => new(principal, roleId,
        scope ?? new AccessGrantScope(AccessGrantScopeKind.Organization, tenantId),
        new AccessGrantSource("manual", "request-1"), DateTimeOffset.UnixEpoch, effectiveUntil);

    sealed class MembershipReader(Uuid memberUserId, Uuid membershipTenantId, string affiliation,
        Uuid? returnedTenantId = null, bool isDeprovisioned = false)
        : ITenantMembershipDirectoryReader
    {
        public ValueTask<TenantMembershipView?> GetAsync(string tenantId, Uuid userId,
            CancellationToken ct = default) => ValueTask.FromResult<TenantMembershipView?>(null);

        public ValueTask<bool> IsMemberAsync(string tenantId, Uuid userId,
            CancellationToken ct = default) => ValueTask.FromResult(false);

        public ValueTask<Page<TenantMembershipView>> ListAsync(Uuid tenantId, int limit,
            string? cursor, CancellationToken ct = default) =>
            ValueTask.FromResult(new Page<TenantMembershipView>(
                tenantId == membershipTenantId
                    ? [new TenantMembershipView(memberUserId, returnedTenantId ?? tenantId,
                        affiliation, IsDeprovisioned: isDeprovisioned)]
                    : [], null));
    }

    sealed class RoleDirectory(Uuid roleId, Uuid? returnedRoleId = null) : IRoleDirectoryReader
    {
        public ValueTask<RoleView?> GetAsync(Uuid tenantId, Uuid requestedRoleId,
            CancellationToken ct = default) => ValueTask.FromResult<RoleView?>(
            roleId == requestedRoleId
                ? new RoleView(returnedRoleId ?? roleId, "Compliance Lead")
                : null);

        public ValueTask<Page<RoleView>> ListAsync(Uuid tenantId, int? limit, string? cursor,
            string? search, bool descending, CancellationToken ct = default) =>
            ValueTask.FromResult(new Page<RoleView>([], null));
    }

    sealed class TeamDirectory(Uuid? returnedTeamId = null) : ITeamDirectoryReader
    {
        public ValueTask<TeamView?> GetAsync(Uuid tenantId, Uuid teamId, CancellationToken ct = default) =>
            ValueTask.FromResult<TeamView?>(new TeamView(returnedTeamId ?? teamId, "Reviewers"));

        public ValueTask<Page<TeamView>> ListAsync(Uuid tenantId, int? limit, string? cursor,
            string? search, bool descending, CancellationToken ct = default) =>
            ValueTask.FromResult(new Page<TeamView>([], null));
    }

    sealed class ProgramDirectory(Uuid programTenantId, bool projected) : IProgramDirectoryReader
    {
        public ValueTask<ProgramView?> GetAsync(Uuid tenantId, Uuid programId,
            CancellationToken ct = default) => ValueTask.FromResult<ProgramView?>(
            projected ? new ProgramView(programTenantId, programId, "Program", "readiness", null, 1,
                new ProgramPlan(null, null, null, null, null, null), Uuid.CreateVersion4(),
                "Admin", DateTimeOffset.UnixEpoch, []) : null);

        public ValueTask<Page<ProgramView>> ListAsync(Uuid tenantId, int limit, string? cursor,
            CancellationToken ct = default) => ValueTask.FromResult(new Page<ProgramView>([], null));

        public ValueTask<Page<ProgramRevisionView>?> ListRevisionsAsync(Uuid tenantId, Uuid programId,
            int limit, string? cursor, CancellationToken ct = default) =>
            ValueTask.FromResult<Page<ProgramRevisionView>?>(new Page<ProgramRevisionView>([], null));

        public ValueTask<ProgramRevisionView?> GetRevisionAsync(Uuid tenantId, Uuid programId,
            long revision, CancellationToken ct = default) =>
            ValueTask.FromResult<ProgramRevisionView?>(null);

        public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
            CancellationToken ct = default) => ValueTask.FromResult(ProjectionCheckpoint.Start);
    }

    sealed class SourceReader(ComplianceProgram? source = null, bool roleDeleted = false,
        bool teamDeleted = false, Member? member = null) : IAggregateReader
    {
        public ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate,
            CancellationToken ct = default) where TAggregate : Aggregate
        {
            if (member is not null && aggregate is Member requestedMember &&
                requestedMember.Id == member.Id)
                return ValueTask.FromResult((TAggregate)(Aggregate)member);
            if (source is not null && source.Stream == aggregate.Stream &&
                aggregate is ComplianceProgram)
                return ValueTask.FromResult((TAggregate)(Aggregate)source);
            switch (aggregate)
            {
                case Role role:
                    Assert.True(role.Define("Program Admin").IsSuccess);
                    if (roleDeleted)
                        Assert.True(role.Delete().IsSuccess);
                    break;
                case Team team:
                    Assert.True(team.Define("Reviewers").IsSuccess);
                    if (teamDeleted)
                        Assert.True(team.Delete().IsSuccess);
                    break;
            }
            return ValueTask.FromResult(aggregate);
        }
    }

    sealed class ScopeSourceReader(DeclaredApplication? application = null,
        DeclaredSystemInstance? instance = null, InformationAsset? asset = null,
        DataFlow? flow = null) : IAggregateReader
    {
        public ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate,
            CancellationToken ct = default) where TAggregate : Aggregate
        {
            if (aggregate is Role role)
                Assert.True(role.Define("Compliance Lead").IsSuccess);
            if (application is not null && aggregate is DeclaredApplication requestedApplication &&
                requestedApplication.Stream == application.Stream)
                return ValueTask.FromResult((TAggregate)(Aggregate)application);
            if (instance is not null && aggregate is DeclaredSystemInstance requestedInstance &&
                requestedInstance.Stream == instance.Stream)
                return ValueTask.FromResult((TAggregate)(Aggregate)instance);
            if (asset is not null && aggregate is InformationAsset requestedAsset &&
                requestedAsset.Stream == asset.Stream)
                return ValueTask.FromResult((TAggregate)(Aggregate)asset);
            if (flow is not null && aggregate is DataFlow requestedFlow &&
                requestedFlow.Stream == flow.Stream)
                return ValueTask.FromResult((TAggregate)(Aggregate)flow);
            return ValueTask.FromResult(aggregate);
        }
    }
}
