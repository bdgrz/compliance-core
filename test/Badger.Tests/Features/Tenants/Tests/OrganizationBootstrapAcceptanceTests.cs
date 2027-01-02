using System.Security.Claims;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Queries;
using Badger.Features.AccessControl.Reactors;
using Badger.Features.AccessControl.Services;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Commands;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Queries;
using Badger.Features.Tenants.Reactors;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Readers;
using Badger.Features.Workforce.Readers;
using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Badger.Tests.Features.Tenants.Tests;

/// <summary>
/// Exercises the production request composition, authoritative permission evaluator, registered reactions and
/// tenant/member projectors. In-memory event and KV persistence are controlled seams, not provider qualification.
/// Authentication has already established the canonical user; the email directory supplies that user's verified email.
/// </summary>
public sealed class OrganizationBootstrapAcceptanceTests
{
    [Fact]
    public async Task ShouldCreateUsableOrganizationGivenVerifiedCreatorAndCompletedBootstrap()
    {
        // Arrange
        await using var host = new Host();
        var tenant = await host.CreateOrganizationAsync();

        // Act
        await host.BootstrapAsync(tenant);
        var owner = await host.ReadAsync(new Tenant(tenant));
        var member = await host.ReadAsync(new Member(tenant, host.Creator));
        var primaries = await host.SendAsync(new GetPrimaryOrgAdmins(tenant), host.Actor);
        var directory = await host.SendAsync(new GetTenant(tenant), host.Actor);
        var membership = await host.SendAsync(new GetTenantMember(tenant, host.Creator), host.Actor);
        var members = await host.SendAsync(new ListTenantMembers(tenant), host.Actor);
        var provisioning = await host.SendAsync(new GetTenantProvisioningStatus(tenant), host.Actor);
        var teamId = Uuid.CreateVersion4();
        var subsequent = await host.SendAsync(new DefineTeam(tenant, teamId, "First working team"), host.Actor);

        // Assert
        Assert.True(owner.IsActive);
        Assert.True(member.IsPrimary);
        Assert.True(primaries.IsSuccess, primaries.Error?.Message);
        var primary = Assert.Single(primaries.Value.Seats);
        Assert.True(primary.IsDesignated);
        Assert.Equal(host.Creator, primary.UserId);
        Assert.Equal(member.MembershipEpisodeId, primary.MembershipEpisodeId);
        Assert.Equal(member.PrimaryDesignationId, primary.DesignationId);
        Assert.True(directory.IsSuccess, directory.Error?.Message);
        Assert.Equal("active", directory.Value.Status);
        Assert.True(membership.IsSuccess, membership.Error?.Message);
        Assert.Equal(host.Creator, membership.Value.UserId);
        Assert.True(membership.Value.IsPrimary);
        Assert.Equal(member.MembershipEpisodeId, membership.Value.MembershipEpisodeId);
        Assert.True(members.IsSuccess, members.Error?.Message);
        Assert.True(Assert.Single(members.Value.Items).IsPrimary);
        Assert.True(provisioning.IsSuccess, provisioning.Error?.Message);
        Assert.Equal("completed", provisioning.Value.Status);
        Assert.True(subsequent.IsSuccess, subsequent.Error?.Message);
        Assert.True((await host.ReadAsync(new Team(tenant, teamId))).IsActive);
    }

    [Fact]
    public async Task ShouldActivateFromCommittedPrimaryGivenSlugConfirmationArrivesLast()
    {
        // Arrange
        await using var host = new Host();
        var tenant = await host.CreateOrganizationAsync();
        await host.CompletePrimaryBeforeSlugAsync(tenant);
        Assert.False((await host.ReadAsync(new Tenant(tenant))).IsActive);
        Assert.True((await host.ReadAsync(new Member(tenant, host.Creator))).IsPrimary);

        // Act
        await host.BootstrapAsync(tenant);
        var organization = await host.SendAsync(new GetTenant(tenant), host.Actor);

        // Assert
        Assert.True((await host.ReadAsync(new Tenant(tenant))).IsActive);
        Assert.True(organization.IsSuccess, organization.Error?.Message);
        Assert.Equal("active", organization.Value.Status);
    }

    [Fact]
    public async Task ShouldReplayCreationAndRefuseChangedIntentGivenStableTenantIdentity()
    {
        // Arrange
        await using var host = new Host();
        var tenant = Uuid.CreateVersion4();
        var request = new RegisterTenant(tenant, "Acme", $"retry-{tenant.ToString()[..8]}", "Acme LLC");
        var first = await host.SendAsync(request, host.Actor);
        Assert.True(first.IsSuccess, first.Error?.Message);
        await host.BootstrapAsync(tenant);
        var before = await host.ReadAsync(new Tenant(tenant));

        // Act
        var exact = await host.SendAsync(request, host.Actor);
        var changed = await host.SendAsync(request with { Name = "Different organization" }, host.Actor);
        var after = await host.ReadAsync(new Tenant(tenant));

        // Assert
        Assert.True(exact.IsSuccess, exact.Error?.Message);
        Assert.Equal(first.Value!.Value, exact.Value!.Value);
        Assert.Equal(RequestErrorKind.Conflict, changed.Error?.Kind);
        Assert.Equal(before.Version, after.Version);
        Assert.Equal(tenant, exact.Value!.Value.TenantId);
    }

    [Fact]
    public async Task ShouldPreservePrimaryAuthorityGivenNoTeamMembershipAndReplayedBootstrap()
    {
        // Arrange
        await using var host = new Host();
        var tenant = await host.CreateOrganizationAsync();
        await host.BootstrapAsync(tenant);
        var before = await host.ReadAsync(new Member(tenant, host.Creator));
        var memberId = RbacIds.Member(tenant, host.Creator);
        await host.MutateAsync(new TeamMember(tenant, BuiltInRbac.AdministratorsTeamId(tenant), memberId),
            owner => owner.Remove());

        // Act
        await host.BootstrapAsync(tenant, replay: true);
        var after = await host.ReadAsync(new Member(tenant, host.Creator));
        var explanation = await host.SendAsync(new GetMemberAccess(tenant, host.Creator), host.Actor);
        var subsequent = await host.SendAsync(new DefineTeam(tenant, Uuid.CreateVersion4(), "Primary-owned team"), host.Actor);

        // Assert
        Assert.Equal(before.PrimaryDesignationId, after.PrimaryDesignationId);
        Assert.True(explanation.IsSuccess, explanation.Error?.Message);
        Assert.Equal(before.PrimaryDesignationId, explanation.Value.PrimaryDesignationId);
        Assert.Contains(RbacPermissions.TenantRbacManage, explanation.Value.EffectivePermissions);
        Assert.Empty(explanation.Value.Paths);
        Assert.Empty(explanation.Value.GrantPaths);
        Assert.True(subsequent.IsSuccess, subsequent.Error?.Message);
        Assert.False((await host.ReadAsync(new TeamMember(tenant,
            BuiltInRbac.AdministratorsTeamId(tenant), memberId))).IsAssigned);
    }

    [Fact]
    public async Task ShouldAllowSelfReleaseOnlyAfterReplacementGivenTwoPhaseDesignation()
    {
        // Arrange
        await using var host = new Host();
        var tenant = await host.CreateOrganizationAsync();
        await host.BootstrapAsync(tenant);
        var first = await host.ReadAsync(new Member(tenant, host.Creator));
        var replacement = Uuid.CreateVersion4();
        var episode = Uuid.CreateVersion4();
        Assert.True((await host.SendAsync(new RegisterMember(episode, tenant, replacement), RequestActor.System)).IsSuccess);
        await host.ProjectMembershipAsync(tenant);
        var designation = new DesignatePrimaryOrgAdmin(Uuid.CreateVersion4(), tenant, replacement, episode);
        Assert.True((await host.SendAsync(designation, host.Actor)).IsSuccess);
        var release = new ReleasePrimaryOrgAdmin(Uuid.CreateVersion4(), tenant, host.Creator,
            first.PrimaryDesignationId, "Replacement accepted");

        // Act
        var pendingRelease = await host.SendAsync(release, host.Actor);
        await host.CompleteDesignationsAsync(tenant);
        var completedRelease = await host.SendAsync(release, host.Actor);
        await host.CompleteDesignationsAsync(tenant);
        var oldMember = await host.ReadAsync(new Member(tenant, host.Creator));
        var newMember = await host.ReadAsync(new Member(tenant, replacement));
        var retained = await host.ReadAsync(new PrimaryOrgAdmins(tenant));
        var replacementActor = Host.ActorOf(replacement);
        var replacementWork = await host.SendAsync(new DefineTeam(tenant, Uuid.CreateVersion4(), "Replacement's team"), replacementActor);

        // Assert
        Assert.False(pendingRelease.IsSuccess);
        Assert.True(completedRelease.IsSuccess, completedRelease.Error?.Message);
        Assert.False(oldMember.IsPrimary);
        Assert.True(newMember.IsPrimary);
        Assert.Equal(1, retained.DesignatedCount);
        Assert.True(retained.HasDesignated(replacement, episode, designation.CommandId));
        Assert.True(replacementWork.IsSuccess, replacementWork.Error?.Message);
    }

    [Fact]
    public async Task ShouldRefuseThirdSeatAndWrongTenantGivenCurrentAdministrator()
    {
        // Arrange
        await using var host = new Host();
        var tenant = await host.CreateOrganizationAsync();
        await host.BootstrapAsync(tenant);
        var replacement = Uuid.CreateVersion4();
        var episode = Uuid.CreateVersion4();
        Assert.True((await host.SendAsync(new RegisterMember(episode, tenant, replacement), RequestActor.System)).IsSuccess);
        Assert.True((await host.SendAsync(new DesignatePrimaryOrgAdmin(Uuid.CreateVersion4(), tenant,
            replacement, episode), host.Actor)).IsSuccess);

        // Act
        var third = await host.SendAsync(new DesignatePrimaryOrgAdmin(Uuid.CreateVersion4(), tenant,
            Uuid.CreateVersion4(), Uuid.CreateVersion4()), host.Actor);
        var otherTenant = await host.SendAsync(new DesignatePrimaryOrgAdmin(Uuid.CreateVersion4(),
            Uuid.CreateVersion4(), host.Creator, episode), host.Actor);
        var stranger = await host.SendAsync(new ReleasePrimaryOrgAdmin(Uuid.CreateVersion4(), tenant,
            host.Creator, (await host.ReadAsync(new Member(tenant, host.Creator))).PrimaryDesignationId,
            "Unauthorized"), Host.ActorOf(Uuid.CreateVersion4()));

        // Assert
        Assert.False(third.IsSuccess);
        Assert.False(otherTenant.IsSuccess);
        Assert.False(stranger.IsSuccess);
        Assert.Equal(2, (await host.ReadAsync(new PrimaryOrgAdmins(tenant))).SeatCount);
    }

    [Fact]
    public async Task ShouldDenyInternalProtocolCommandsGivenAuthenticatedPrimaryAdministrator()
    {
        // Arrange
        await using var host = new Host();
        var tenant = await host.CreateOrganizationAsync();
        await host.BootstrapAsync(tenant);
        var primary = await host.ReadAsync(new Member(tenant, host.Creator));

        // Act
        var mark = await host.SendAsync(new MarkMemberPrimary(tenant, host.Creator,
            primary.MembershipEpisodeId, primary.PrimaryDesignationId), host.Actor);
        var unmark = await host.SendAsync(new UnmarkMemberPrimary(tenant, host.Creator,
            primary.MembershipEpisodeId, primary.PrimaryDesignationId), host.Actor);
        var outcome = await host.SendAsync(new RecordPrimaryMarkOutcome(tenant, host.Creator,
            primary.MembershipEpisodeId, primary.PrimaryDesignationId), host.Actor);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, mark.Error?.Kind);
        Assert.Equal(RequestErrorKind.Forbidden, unmark.Error?.Kind);
        Assert.Equal(RequestErrorKind.Forbidden, outcome.Error?.Kind);
        Assert.True((await host.ReadAsync(new Member(tenant, host.Creator))).IsPrimary);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldDenyCreationGivenUnverifiedOrAnonymousIdentity(bool anonymous)
    {
        // Arrange
        await using var host = new Host(verified: false);

        // Act
        var result = await host.SendAsync(new RegisterTenant(Uuid.CreateVersion4(), "Acme", "unverified", "Acme LLC"),
            anonymous ? RequestActor.Anonymous : host.Actor);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(anonymous ? RequestErrorKind.Unauthorized : RequestErrorKind.Forbidden, result.Error?.Kind);
    }

    sealed class Host : IAsyncDisposable
    {
        readonly ApplicationFixture _fixture;
        public Uuid Creator { get; } = Uuid.CreateVersion4();
        public ClaimsPrincipal Actor => ActorOf(Creator);

        public Host(bool verified = true)
        {
            _fixture = new ApplicationFixture(builder =>
            {
                var services = builder.Services;
                TestHostEnvironment.AddTo(services);
                services.AddCompliance(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Fitz:Endpoint"] = "ws://127.0.0.1:1/ws",
                    ["Fitz:ApplicationName"] = "organization-bootstrap-acceptance",
                    ["Cassie:ConnectionString"] = "Host=127.0.0.1;Port=1;Database=postgres;Username=root;Password=test;SSL Mode=Disable",
                }).Build());
                var events = new InMemoryEventStore();
                services.AddSingleton<IEventStore>(events);
                services.AddSingleton<IDomainEventReader>(events);
                services.AddSingleton<IKvClient>(new InMemoryKvClient());
                services.AddSingleton<IProjectionCheckpointStore, InMemoryProjectionCheckpointStore>();
                services.RemoveAll<IEmailAddressDirectoryReader>();
                services.AddSingleton<IEmailAddressDirectoryReader>(new VerifiedEmailDirectory(Creator, verified));
                // Optional presentation enrichment is outside this source/bootstrap contract. It supplies no authority.
                services.RemoveAll<IPersonMemberDisplayReader>();
                services.RemoveAll<IUserDisplayNameReader>();
            });
        }

        public static ClaimsPrincipal ActorOf(Uuid userId) => new(new ClaimsIdentity(
            [new Claim("iss", "bdgrz"), new Claim("sub", userId.ToString())], "BdgrzSession"));

        public async Task<Uuid> CreateOrganizationAsync()
        {
            var result = await SendAsync(new RegisterTenant(Uuid.CreateVersion4(), "Acme", $"bootstrap-{Creator.ToString()[..8]}", "Acme LLC"), Actor);
            Assert.True(result.IsSuccess, result.Error?.Message);
            return result.Value!.Value.TenantId;
        }

        public async Task BootstrapAsync(Uuid tenant, bool replay = false)
        {
            // Run slug reservation/confirmation first. Primary completion must activate the tenant from source facts.
            await ReactAsync<TenantRegistrationReactor>(tenant);
            await ReactAsync<TenantSlugReactor>(tenant);
            await ReactAsync<TenantRbacBootstrapReactor>(tenant, replay);
            await CompleteDesignationsAsync(tenant);
            await ReactAsync<TenantSelfServiceActivationReactor>(tenant);
            await ProjectAsync("TenantDirectory", tenant);
            await ProjectMembershipAsync(tenant);
        }

        public async Task CompletePrimaryBeforeSlugAsync(Uuid tenant)
        {
            await ReactAsync<TenantRbacBootstrapReactor>(tenant);
            await CompleteDesignationsAsync(tenant);
        }

        public async Task CompleteDesignationsAsync(Uuid tenant)
        {
            await ReactAsync<PrimaryOrgAdminReactor>(tenant);
            await ReactAsync<PrimaryMemberOutcomeReactor>(tenant);
            await ProjectMembershipAsync(tenant);
        }

        public Task ProjectMembershipAsync(Uuid tenant) => ProjectAsync("TenantMembership", tenant);

        public ValueTask<T> ReadAsync<T>(T owner) where T : Aggregate =>
            _fixture.Services.GetRequiredService<IAggregateReader>().HydrateAsync(owner);

        public async Task MutateAsync<T>(T owner, Func<T, Result> mutation) where T : Aggregate
        {
            var result = await _fixture.Services.GetRequiredService<IAggregateExecutor>().ExecuteAsync(owner,
                item => AggregateOutcome.CommitOnSuccess(mutation(item)), new RequestDispatchContext(RequestActor.System));
            Assert.True(result.IsSuccess, result.Error?.Message);
        }

        public ValueTask<Result> SendAsync(IRequest request, ClaimsPrincipal actor) =>
            _fixture.Services.GetRequiredService<IRequestBus>().SendAsync(request, actor);

        public ValueTask<Result<T>> SendAsync<T>(IRequest<T> request, ClaimsPrincipal actor) =>
            _fixture.Services.GetRequiredService<IRequestBus>().SendAsync(request, actor);

        async Task ReactAsync<T>(Uuid tenant, bool replay = false) where T : IReactor
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var tenantId = new TenantId(tenant.ToString());
            if (replay)
            {
                var identity = IdentityFor<T>();
                await _fixture.Services.GetRequiredService<IProjectionCheckpointStore>().SaveAsync(identity,
                    ProjectionCheckpoint.Start, deadline.Token);
            }

            if (typeof(T) == typeof(TenantRegistrationReactor))
                await _fixture.RunProcessorUntilIdleAsync<TenantRegistrationReactor>(ct: deadline.Token);
            else if (typeof(T) == typeof(TenantSlugReactor))
                await _fixture.RunProcessorUntilIdleAsync<TenantSlugReactor>(ct: deadline.Token);
            else if (typeof(T) == typeof(TenantRbacBootstrapReactor))
                await _fixture.RunProcessorUntilIdleAsync<TenantRbacBootstrapReactor>(ct: deadline.Token);
            else if (typeof(T) == typeof(TenantSelfServiceActivationReactor))
                await _fixture.RunProcessorUntilIdleAsync<TenantSelfServiceActivationReactor>(tenantId, deadline.Token);
            else if (typeof(T) == typeof(PrimaryOrgAdminReactor))
                await _fixture.RunProcessorUntilIdleAsync<PrimaryOrgAdminReactor>(tenantId, deadline.Token);
            else if (typeof(T) == typeof(PrimaryMemberOutcomeReactor))
                await _fixture.RunProcessorUntilIdleAsync<PrimaryMemberOutcomeReactor>(tenantId, deadline.Token);
            else
                throw new InvalidOperationException($"No processor runner is configured for {typeof(T).Name}.");
        }

        static CheckpointIdentity IdentityFor<T>() where T : IReactor => typeof(T) == typeof(TenantRbacBootstrapReactor)
            ? new CheckpointIdentity("TenantRbacBootstrap", EventStreamPattern.ForPattern("bdgrz", "tenants"))
            : throw new InvalidOperationException($"No checkpoint identity is configured for replaying {typeof(T).Name}.");

        async Task ProjectAsync(string name, Uuid tenant)
        {
            if (name == "TenantDirectory")
                await _fixture.RunProcessorUntilIdleAsync<TenantDirectoryProjector>(ct: TestContext.Current.CancellationToken);
            else if (name == "TenantMembership")
                await _fixture.RunProcessorUntilIdleAsync<TenantMembershipProjector>(new TenantId(tenant.ToString()),
                    TestContext.Current.CancellationToken);
            else
                throw new InvalidOperationException($"No projector is configured for {name}.");
        }

        public ValueTask DisposeAsync() => _fixture.DisposeAsync();
    }

    sealed class VerifiedEmailDirectory(Uuid owner, bool verified) : IEmailAddressDirectoryReader
    {
        public ValueTask<EmailAddressView?> GetAsync(string emailAddress, CancellationToken ct = default) =>
            ValueTask.FromResult<EmailAddressView?>(emailAddress == "creator@example.com"
                ? new EmailAddressView(owner, emailAddress, verified) : null);

        public ValueTask<Page<EmailAddressView>> ListAsync(Uuid userId, int? limit, string? cursor,
            CancellationToken ct = default) => ValueTask.FromResult(new Page<EmailAddressView>(
                userId == owner ? [new EmailAddressView(owner, "creator@example.com", verified)] : [], null));
    }
}
