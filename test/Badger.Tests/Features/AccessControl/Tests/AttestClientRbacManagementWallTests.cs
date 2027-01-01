using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Queries;
using Badger.Features.Incidents.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Readers;
using Badger.Features.Workforce.Readers;
namespace Badger.Tests.Features.AccessControl.Tests;

public sealed class AttestClientRbacManagementWallTests
{
    static readonly Uuid Tenant = Uuid.CreateVersion4();
    static readonly Uuid User = Uuid.CreateVersion4();

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task ShouldDenyClientTeamAdministrationGivenActualAttestHistory(bool revoked, bool mcp)
    {
        // Arrange
        await using var provider = Compose();
        var teamId = Uuid.CreateVersion4();
        await AttestAssignmentHistoryFixture.SeedAsync(provider, Tenant, User, revoked: revoked);
        await using var scope = provider.CreateAsyncScope();

        // Act
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(
            new DefineTeam(Tenant, teamId, "Client operations"), Context(mcp), CancellationToken.None);
        var retained = await ProgramManagementServices.HydrateAsync(provider, new Team(Tenant, teamId));

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
        Assert.Contains("Attest", result.Error!.Message, StringComparison.Ordinal);
        Assert.False(retained.IsActive);
        Assert.Equal(0UL, retained.CommittedStreamPosition);
    }

    [Fact]
    public async Task ShouldPreserveAdministrationReadsButDenyTeamDeletionGivenHistoricalAttestAssignment()
    {
        // Arrange
        await using var provider = Compose();
        var teamId = Uuid.CreateVersion4();
        await using var scope = provider.CreateAsyncScope();
        var bus = scope.ServiceProvider.GetRequiredService<IRequestBus>();
        var created = await bus.DispatchAsync(new DefineTeam(Tenant, teamId, "Client operations"), Context(), CancellationToken.None);
        Assert.True(created.IsSuccess, created.Error?.Message);
        await AttestAssignmentHistoryFixture.SeedAsync(provider, Tenant, User, revoked: true);

        // Act
        var deleted = await bus.DispatchAsync(new DeleteTeam(Tenant, teamId), Context(), CancellationToken.None);
        var read = await bus.DispatchAsync(new GetTenantMember(Tenant, User), Context(), CancellationToken.None);
        var retained = await ProgramManagementServices.HydrateAsync(provider, new Team(Tenant, teamId));

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, deleted.Error?.Kind);
        Assert.True(read.IsSuccess, read.Error?.Message);
        Assert.Equal(User, read.Value!.UserId);
        Assert.True(retained.IsActive);
        Assert.Equal(1UL, retained.CommittedStreamPosition);
    }

    [Theory]
    [InlineData("advisory", true)]
    [InlineData("attest", false)]
    public async Task ShouldPermitClientTeamAdministrationGivenNoSameClientActualAttestHistory(string practice, bool sameClient)
    {
        // Arrange
        await using var provider = Compose();
        var teamId = Uuid.CreateVersion4();
        await AttestAssignmentHistoryFixture.SeedAsync(provider, sameClient ? Tenant : Uuid.CreateVersion4(), User, practice: practice);
        await using var scope = provider.CreateAsyncScope();

        // Act
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(
            new DefineTeam(Tenant, teamId, "Client operations"), Context(), CancellationToken.None);
        var retained = await ProgramManagementServices.HydrateAsync(provider, new Team(Tenant, teamId));

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.True(retained.IsActive);
    }

    [Fact]
    public async Task ShouldPreserveTrustedSystemTeamBootstrapGivenProductionComposition()
    {
        // Arrange
        await using var provider = Compose();
        var teamId = Uuid.CreateVersion4();
        await using var scope = provider.CreateAsyncScope();

        // Act
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().SendAsync(
            new DefineTeam(Tenant, teamId, "System team"), RequestActor.System, TestContext.Current.CancellationToken);
        var retained = await ProgramManagementServices.HydrateAsync(provider, new Team(Tenant, teamId));

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.True(retained.IsActive);
    }

    [Theory]
    [InlineData("wrong_user")]
    [InlineData("wrong_tenant")]
    public async Task ShouldDenyClientAdministrationGivenMismatchedReturnedMembershipIdentity(string identity)
    {
        // Arrange
        await using var provider = Compose(identity: identity);
        await using var scope = provider.CreateAsyncScope();

        // Act
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(
            new DefineTeam(Tenant, Uuid.CreateVersion4(), "Client operations"), Context(), CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, result.Error?.Kind);
    }

    [Fact]
    public async Task ShouldDenyClientAdministrationGivenNoOrdinaryGrantAndNoAttestHistory()
    {
        // Arrange
        await using var provider = Compose(allowed: false);
        await using var scope = provider.CreateAsyncScope();

        // Act
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(
            new DefineTeam(Tenant, Uuid.CreateVersion4(), "Client operations"), Context(), CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
    }

    static RequestDispatchContext Context(bool mcp = false) => new(ProgramManagementServices.Actor(User),
        mcp ? new McpInvocation("synthetic.rbac") : new HttpInvocation("POST", "/synthetic", "/synthetic", "synthetic"));

    [Fact]
    public async Task ShouldDenyAccessGrantRevocationGivenTrustedSystemActor()
    {
        // Arrange
        await using var provider = Compose();
        await using var scope = provider.CreateAsyncScope();

        // Act
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().SendAsync(
            new RevokeAccessGrant(Tenant, Uuid.CreateVersion4()), RequestActor.System, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
        Assert.Contains("authenticated member", result.Error!.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ShouldAllowCustomRoleGivenOrdinaryClientAdministrationGrant()
    {
        // Arrange
        await using var provider = Compose();
        await using var scope = provider.CreateAsyncScope();

        // Act
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(
            new DefineRole(Tenant, Uuid.CreateVersion4(), "Custom role"), Context(), CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
    }

    static ServiceProvider Compose(bool allowed = true, string identity = "valid")
    {
        var services = new ServiceCollection();
        services.AddCompliance(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
            ["Fitz:ApplicationName"] = "compliance",
        }).Build(), developerAuthentication: true);
        var events = new InMemoryEventStore();
        services.AddSingleton<IEventStore>(events);
        services.AddSingleton<IDomainEventReader>(events);
        services.AddSingleton<IKvClient>(new InMemoryKvClient());
        services.AddSingleton<ITenantActivity>(new ActiveTenant());
        services.AddSingleton<ITenantMembershipDirectoryReader>(new Memberships(identity));
        services.AddSingleton<IPersonMemberDisplayReader>(new NoRosterName());
        services.AddSingleton<IPermissionAuthorizer>(new RecordingPermissionAuthorizer(allowed));
        services.AddSingleton<IAccessGrantPermissionAuthorizer>(new PermissionBackedAccessGrantPermissionAuthorizer(
            new RecordingPermissionAuthorizer(allowed)));
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    // This fixture controls member authorization; it does not seed a Person projection.
    sealed class NoRosterName : IPersonMemberDisplayReader
    {
        public ValueTask<string?> ReadAsync(Uuid tenantId, Uuid userId, CancellationToken ct = default) =>
            ValueTask.FromResult<string?>(null);
    }

    sealed class Memberships(string identity) : ITenantMembershipDirectoryReader
    {
        public ValueTask<TenantMembershipView?> GetAsync(string tenantId, Uuid userId, CancellationToken ct = default) =>
            ValueTask.FromResult<TenantMembershipView?>(tenantId == Tenant.ToString() && userId == User
                ? new TenantMembershipView(identity == "wrong_user" ? Uuid.CreateVersion4() : User, identity == "wrong_tenant" ? Uuid.CreateVersion4() : Tenant, "client_personnel") : null);
        public ValueTask<bool> IsMemberAsync(string tenantId, Uuid userId, CancellationToken ct = default) =>
            ValueTask.FromResult(tenantId == Tenant.ToString() && userId == User);
        public ValueTask<Page<TenantMembershipView>> ListAsync(Uuid tenantId, int limit, string? cursor,
            CancellationToken ct = default) => ValueTask.FromResult(new Page<TenantMembershipView>([], null));
    }
}
