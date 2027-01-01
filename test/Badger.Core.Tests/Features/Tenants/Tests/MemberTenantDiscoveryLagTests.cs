using System.Security.Claims;
using Badger.Tests.Testing;
using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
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
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Tests.Features.AccessControl.Tests;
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
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Commands;
using Badger.Features.Tenants.Handlers;
using Badger.Features.Tenants.Queries;
using Badger.Features.Tenants.Readers;
using Badger.Tests;
namespace Badger.Tests.Features.Tenants.Tests;

public sealed class MemberTenantDiscoveryLagTests
{
    [Fact]
    public async Task ShouldHideTenantMetadataGivenGuestExpiryBeforeMembershipProjection()
    {
        // Arrange
        var userId = Uuid.CreateVersion4();
        var tenantId = Uuid.CreateVersion4();
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(new InMemoryEventStore());
        services.AddPortia();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var writer = scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
        await SeedTenantAsync(writer, tenantId, userId, "Expired Guest Org", "expired-guest-org",
            "guest", DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1));
        var activeTenants = new ActiveTenants(tenantId);
        var projectedMemberships = new FixedMembershipDirectory(true);
        var projectedTenants = new TenantViews(
            new TenantView(tenantId, "Expired Guest Org", "expired-guest-org"));
        var list = new ListMyTenantsHandler(activeTenants, projectedMemberships,
            projectedTenants, reader);
        var resolve = new ResolveMyTenantSlugHandler(reader, projectedMemberships);
        var actor = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("iss", "bdgrz"), new Claim("sub", userId.ToString())], "BdgrzSession"));

        // Act
        var tenants = await list.HandleAsync(new RequestContext<ListMyTenants>(new ListMyTenants(),
            actor), CancellationToken.None);
        var slug = await resolve.HandleAsync(new RequestContext<ResolveMyTenantSlug>(
            new ResolveMyTenantSlug("expired-guest-org"), actor), CancellationToken.None);

        // Assert
        Assert.True(await projectedMemberships.IsMemberAsync(tenantId.ToString(), userId, TestContext.Current.CancellationToken));
        Assert.Empty(tenants.Value.Items);
        Assert.Equal(RequestErrorKind.NotFound, slug.Error?.Kind);
    }

    [Fact]
    public async Task ShouldHideTenantMetadataGivenSuspensionBeforeMembershipProjection()
    {
        // Arrange
        var userId = Uuid.CreateVersion4();
        var suspendedTenantId = Uuid.CreateVersion4();
        var activeTenantId = Uuid.CreateVersion4();
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(new InMemoryEventStore());
        services.AddPortia();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var writer = scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
        await SeedTenantAsync(writer, suspendedTenantId, userId, "Suspended", "suspended-org",
            "client_personnel");
        await SeedTenantAsync(writer, activeTenantId, userId, "Active", "active-org",
            "firm_staff");
        var activeTenants = new ActiveTenants(suspendedTenantId, activeTenantId);
        var projectedMemberships = new FixedMembershipDirectory(true);
        var projectedTenants = new TenantViews(
            new TenantView(suspendedTenantId, "Suspended", "suspended-org"),
            new TenantView(activeTenantId, "Active", "active-org"));
        var list = new ListMyTenantsHandler(activeTenants, projectedMemberships,
            projectedTenants, reader);
        var resolve = new ResolveMyTenantSlugHandler(reader, projectedMemberships);
        var actor = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("iss", "bdgrz"), new Claim("sub", userId.ToString())], "BdgrzSession"));
        var before = await list.HandleAsync(new RequestContext<ListMyTenants>(new ListMyTenants(),
            actor), CancellationToken.None);
        Assert.True(before.IsSuccess);
        Assert.Equal(2, before.Value.Items.Length);

        // Act: the source event commits; the membership projection deliberately remains active.
        var member = await reader.HydrateAsync(new Member(suspendedTenantId, userId), TestContext.Current.CancellationToken);
        Assert.True(member.Suspend(RbacIds.Member(suspendedTenantId, Uuid.CreateVersion4()),
            "Administrator", DateTimeOffset.UtcNow, "Access review.").IsSuccess);
        await writer.SaveAsync(member, new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);
        var after = await list.HandleAsync(new RequestContext<ListMyTenants>(new ListMyTenants(),
            actor), CancellationToken.None);
        var suspendedSlug = await resolve.HandleAsync(new RequestContext<ResolveMyTenantSlug>(
            new ResolveMyTenantSlug("suspended-org"), actor), CancellationToken.None);
        var activeSlug = await resolve.HandleAsync(new RequestContext<ResolveMyTenantSlug>(
            new ResolveMyTenantSlug("active-org"), actor), CancellationToken.None);

        // Assert
        Assert.True(await projectedMemberships.IsMemberAsync(suspendedTenantId.ToString(), userId, TestContext.Current.CancellationToken));
        Assert.True(after.IsSuccess);
        Assert.Equal(activeTenantId, Assert.Single(after.Value.Items).TenantId);
        Assert.False(suspendedSlug.IsSuccess);
        Assert.Equal(RequestErrorKind.NotFound, suspendedSlug.Error?.Kind);
        Assert.True(activeSlug.IsSuccess);
        Assert.Equal(activeTenantId, activeSlug.Value.TenantId);
    }

    [Fact]
    public async Task ShouldExposeCompletedPrimaryGivenTenantDiscoveryBeforeMembershipProjection()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var designationId = Uuid.CreateVersion4();
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(new InMemoryEventStore());
        services.AddPortia();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var writer = scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
        await SeedTenantAsync(writer, tenantId, userId, "Primary organization", "primary-organization",
            "client_personnel");
        var member = await reader.HydrateAsync(new Member(tenantId, userId), TestContext.Current.CancellationToken);
        Assert.True(member.MarkPrimary(designationId, member.MembershipEpisodeId).IsSuccess);
        await writer.SaveAsync(member, new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);
        var primaries = new PrimaryOrgAdmins(tenantId);
        Assert.True(primaries.Designate(designationId, userId, member.MembershipEpisodeId).IsSuccess);
        Assert.True(primaries.RecordOutcome(designationId, userId, member.MembershipEpisodeId, null).IsSuccess);
        await writer.SaveAsync(primaries, new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);
        var list = new ListMyTenantsHandler(new ActiveTenants(tenantId), new FixedMembershipDirectory(true),
            new TenantViews(new TenantView(tenantId, "Primary organization", "primary-organization")), reader);
        var actor = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("iss", "bdgrz"), new Claim("sub", userId.ToString())], "BdgrzSession"));

        // Act
        var result = await list.HandleAsync(new RequestContext<ListMyTenants>(new ListMyTenants(), actor),
            CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        var tenant = Assert.Single(result.Value.Items);
        Assert.True(tenant.IsPrimary);
        Assert.Equal(designationId, tenant.PrimaryDesignationId);
        Assert.Equal(member.MembershipEpisodeId, tenant.MembershipEpisodeId);
    }

    static async Task SeedTenantAsync(IAggregateWriter writer, Uuid tenantId, Uuid userId,
        string name, string slug, string affiliation, DateOnly? membershipExpiresOn = null)
    {
        var tenant = new Tenant(tenantId);
        Assert.True(tenant.Register(userId, name, slug).IsSuccess);
        Assert.True(tenant.ConfirmSlug(slug).IsSuccess);
        await writer.SaveAsync(tenant, new RequestDispatchContext(RequestActor.System));
        var reservation = new TenantSlug(slug);
        Assert.True(reservation.Register(tenantId).IsSuccess);
        await writer.SaveAsync(reservation, new RequestDispatchContext(RequestActor.System));
        var member = new Member(tenantId, userId);
        Assert.True(member.Register(affiliation, membershipExpiresOn,
                programIds: affiliation == "guest" ? [Uuid.CreateVersion4()] : null).IsSuccess);
        await writer.SaveAsync(member, new RequestDispatchContext(RequestActor.System));
    }

    sealed class ActiveTenants(params Uuid[] tenantIds) : ITenantDirectory
    {
        public async IAsyncEnumerable<TenantId> GetActiveTenantsAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
        {
            foreach (var tenantId in tenantIds)
                yield return new TenantId(tenantId.ToString());
            await Task.CompletedTask;
        }

        public async IAsyncEnumerable<TenantLifecycleChange> WatchAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
        {
            await Task.CompletedTask;
            yield break;
        }
    }

    sealed class TenantViews(params TenantView[] tenants) : ITenantDirectoryReader
    {
        public ValueTask<TenantView?> GetAsync(Uuid tenantId, CancellationToken ct = default) =>
            ValueTask.FromResult(tenants.SingleOrDefault(tenant => tenant.TenantId == tenantId));

        public ValueTask<Page<TenantView>> ListAsync(int limit, string? cursor,
            CancellationToken ct = default) =>
            ValueTask.FromResult(new Page<TenantView>(tenants.ToImmutableArray(), null));
    }
}
