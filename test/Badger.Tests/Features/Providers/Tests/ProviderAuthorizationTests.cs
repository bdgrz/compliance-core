using System.Security.Claims;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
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
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.History;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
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
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Reactors;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Authorizers;
using Badger.Features.Providers.Commands;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Queries;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Events;
using Badger.Features.Tenants.Readers;
using Badger.Tests;
namespace Badger.Tests.Features.Providers.Tests;

public sealed class ProviderAuthorizationTests
{
    [Theory]
    [InlineData("organization", false, null)]
    [InlineData("organization", true, null)]
    [InlineData("read_only", false, null)]
    [InlineData("read_only", true, RequestErrorKind.Forbidden)]
    [InlineData("program", false, RequestErrorKind.Forbidden)]
    [InlineData("program", true, RequestErrorKind.Forbidden)]
    [InlineData("missing", false, RequestErrorKind.NotFound)]
    [InlineData("suspended", true, RequestErrorKind.NotFound)]
    [InlineData("unprojected_suspension", true, RequestErrorKind.Forbidden)]
    [InlineData("inactive", false, RequestErrorKind.Forbidden)]
    [InlineData("tenant_suspended", true, RequestErrorKind.Forbidden)]
    [InlineData("firm_staff", false, RequestErrorKind.Forbidden)]
    [InlineData("operator", true, RequestErrorKind.Unauthorized)]
    public async Task ShouldEnforceOrganizationAuthorityGivenActualGrantAndRequestPipeline(
        string condition, bool write, RequestErrorKind? expected)
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var roleId = Uuid.CreateVersion4();
        string[] allowed = condition == "read_only" ? [RbacPermissions.TenantAccess] :
            [RbacPermissions.TenantAccess, RbacPermissions.ProviderInventoryManage];
        var services = new ServiceCollection();
        var store = new InMemoryEventStore();
        var grants = new Grants(tenantId, userId, roleId, condition == "program");
        services.AddSingleton<IEventStore>(store);
        services.AddSingleton<IDomainEventReader>(store);
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<ITenantMembershipDirectoryReader>(new FixedMembershipDirectory(condition != "missing",
            condition == "firm_staff" ? "firm_staff" : "client_personnel", condition == "suspended"));
        services.AddSingleton<IAccessGrantDirectory>(grants);
        services.AddSingleton<ITeamMemberDirectoryReader, NoTeams>();
        services.AddSingleton<IRolePermissionDirectoryReader>(new RolePermissions(allowed));
        services.AddScoped<IMemberAccessEligibility, EventSourcedMemberAccessEligibility>();
        services.AddScoped<ITenantActivity, EventSourcedTenantActivity>();
        services.AddScoped<IAccessGrantPermissionAuthorizer, AccessGrantPermissionAuthorizer>();
        services.AddPortia().AddRequestAuthorizer<ProviderAuthorizer>()
            .AddRequestHandler<ProviderReadAuthorizationProbeHandler>()
            .AddRequestHandler<ProviderWriteAuthorizationProbeHandler>();
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await ProgramManagementServices.SeedAsync(provider, new Tenant(tenantId), tenant =>
        {
            Assert.True(tenant.Register(userId, "Organization", "provider-test").IsSuccess);
            if (condition != "inactive")
                Assert.True(tenant.ConfirmSlug("provider-test").IsSuccess);
            if (condition == "tenant_suspended")
                Assert.True(tenant.Suspend(userId, "Provider authorization test", DateTimeOffset.UnixEpoch).IsSuccess);
            return Result.Success;
        });
        await ProgramManagementServices.SeedAsync(provider, new Member(tenantId, userId), member =>
        {
            Assert.True(member.Register(condition == "firm_staff" ? "firm_staff" : "client_personnel").IsSuccess);
            if (condition == "unprojected_suspension")
                Assert.True(member.Suspend(RbacIds.Member(tenantId, userId), "Admin", DateTimeOffset.UtcNow, "Review").IsSuccess);
            return Result.Success;
        });
        await using (var scope = provider.CreateAsyncScope())
        {
            grants.MembershipEpisodeId = (await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
                .HydrateAsync(new Member(tenantId, userId), TestContext.Current.CancellationToken)).MembershipEpisodeId;
        }
        await ProgramManagementServices.SeedAsync(provider, new Role(tenantId, roleId), role => role.Define("Authored role"));
        foreach (var permission in allowed)
            await RbacPermissionFacts.GrantAsync(provider, tenantId, roleId, permission);
        var actor = condition == "operator" ? new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("iss", "platform"), new Claim("sub", userId.ToString()), new Claim("role", "operator")], "Operator"))
            : ProgramManagementServices.Actor(userId);
        var scenario = RequestScenario.For(provider).GivenActor(actor);

        // Act
        RequestError? error;
        if (write)
        {
            var call = scenario.When(new RecordProvider(Uuid.CreateVersion4(), tenantId, new ProviderContent("Provider", "Supplier")), TestContext.Current.CancellationToken);
            error = (expected is { } denied ? await call.ExpectDenied(denied).ExpectNotHandled() : await call.ExpectSuccess().ExpectHandled()).Error;
        }
        else
        {
            var call = scenario.When(new GetProvider(tenantId, Uuid.CreateVersion4()), TestContext.Current.CancellationToken);
            error = (expected is { } denied ? await call.ExpectDenied(denied).ExpectNotHandled() : await call.ExpectSuccess().ExpectHandled()).Error;
        }

        // Assert
        Assert.Equal(expected, error?.Kind);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldGrantProviderAuthoringOnlyToManagersGivenTenantRegistration(bool historical)
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var ev = DomainEventSeed.Attach(new TenantRegistered(tenantId, Uuid.CreateVersion4(), "Organization", "provider-test"),
            tenantId, 1, occurredOn: historical ? DateTimeOffset.UtcNow.AddYears(-1) : DateTimeOffset.UtcNow);
        var scenario = new ReactorScenario().Given(ev);

        // Act
        await scenario.RunAsync(new TenantRbacBootstrapReactor(TypedReactionBus.For(scenario)), "TenantRbacBootstrap",
            EventStreamPattern.ForPattern("bdgrz", "tenants"), TestContext.Current.CancellationToken);

        // Assert
        var grants = TypedReactionBus.Sent(scenario).OfType<AssignRolePermission>()
            .Where(grant => grant.Permission == RbacPermissions.ProviderInventoryManage).ToArray();
        Assert.Equal(2, grants.Length);
        Assert.Equal(new[] { BuiltInRbac.TenantAdministrationRoleId(tenantId), BuiltInRbac.ComplianceManagementRoleId(tenantId) }.Order(),
            grants.Select(static request => request.RoleId).Order());
    }

    sealed class Grants(Uuid tenantId, Uuid userId, Uuid roleId, bool programOnly) : IAccessGrantDirectory
    {
        public Uuid? MembershipEpisodeId { get; set; }
        readonly AccessGrantView _grant = new(tenantId, Uuid.CreateVersion4(), new AccessGrantTerms(
            new AccessGrantPrincipal(AccessGrantPrincipalKind.Member, RbacIds.Member(tenantId, userId)), roleId,
            new AccessGrantScope(programOnly ? AccessGrantScopeKind.Program : AccessGrantScopeKind.Organization,
                programOnly ? Uuid.CreateVersion4() : tenantId), new AccessGrantSource("manual", "source"),
            ActorReference.ForMember(RbacIds.Member(tenantId, userId), "Admin"), DateTimeOffset.UtcNow.AddDays(-1), null), null, null);

        public ValueTask<AccessGrantSetView> ListAsync(Uuid requestedTenantId, CancellationToken ct = default) =>
            ValueTask.FromResult(new AccessGrantSetView(requestedTenantId, 1, [_grant]));
        public ValueTask<AccessGrantView?> GetAsync(Uuid requestedTenantId, Uuid grantId, CancellationToken ct = default) =>
            ValueTask.FromResult<AccessGrantView?>(grantId == _grant.GrantId ? _grant : null);
        public ValueTask<Uuid?> GetMembershipEpisodeIdAsync(Uuid requestedTenantId, Uuid grantId,
            CancellationToken ct = default) => ValueTask.FromResult(MembershipEpisodeId);
        public ValueTask<IReadOnlySet<Uuid>> FindPendingRevocationsAsync(Uuid requestedTenantId, IReadOnlySet<Uuid> ids,
            CancellationToken ct = default) => ValueTask.FromResult<IReadOnlySet<Uuid>>(new HashSet<Uuid>());
    }

    sealed class NoTeams : ITeamMemberDirectoryReader
    {
        public ValueTask<Page<TeamMemberView>> ListAsync(Uuid tenantId, Uuid teamId, int? limit, string? cursor,
            string? search, bool descending, CancellationToken ct = default) => ValueTask.FromResult(new Page<TeamMemberView>([], null));
    }

    sealed class RolePermissions(IReadOnlyList<string> allowed) : IRolePermissionDirectoryReader
    {
        public ValueTask<Page<RolePermissionView>> ListAsync(Uuid tenantId, Uuid roleId, int? limit, string? cursor,
            string? search, bool descending, CancellationToken ct = default) => ValueTask.FromResult(new Page<RolePermissionView>(
                allowed.Select(permission => new RolePermissionView(roleId, permission, Uuid.CreateVersion4(), 1)).ToImmutableArray(), null));
    }
}
