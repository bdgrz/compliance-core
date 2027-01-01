using System.Security.Claims;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Tenants.Services;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Commands;
using Badger.Tests;
namespace Badger.Tests.Features.Tenants.Tests;

public sealed class RegisterTenantSlugAvailabilityGuardTests
{
    [Fact]
    public async Task ShouldAllowRegistrationGivenUnclaimedSlug()
    {
        // Arrange
        await using var fixture = new StoreFixture();
        var guard = new RegisterTenantSlugAvailabilityGuard(fixture.Repository);
        var context = Context(new RegisterTenant(Uuid.CreateVersion4(), "Acme", "acme"));

        // Act
        var result = await guard.GuardAsync(context, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task ShouldRejectRegistrationGivenOtherTenantOwnsSlug()
    {
        // Arrange
        await using var fixture = new StoreFixture();
        var occupied = await fixture.Repository.HydrateAsync(new TenantSlug("acme"), CancellationToken.None);
        _ = occupied.Register(Uuid.CreateVersion4());
        await fixture.Repository.SaveAsync(
            occupied, new RequestDispatchContext(RequestActor.System), CancellationToken.None);
        var guard = new RegisterTenantSlugAvailabilityGuard(fixture.Repository);
        var context = Context(new RegisterTenant(Uuid.CreateVersion4(), "Acme", "acme"));

        // Act
        var result = await guard.GuardAsync(context, CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error.Kind);
    }

    [Fact]
    public async Task ShouldAllowRetryGivenOwnedSlug()
    {
        // Arrange
        await using var fixture = new StoreFixture();
        var context = Context(new RegisterTenant(Uuid.CreateVersion4(), "Acme", "acme"));
        var owned = await fixture.Repository.HydrateAsync(new TenantSlug("acme"), CancellationToken.None);
        _ = owned.Register(context.Request.TenantId);
        await fixture.Repository.SaveAsync(
            owned, new RequestDispatchContext(RequestActor.System), CancellationToken.None);
        var guard = new RegisterTenantSlugAvailabilityGuard(fixture.Repository);

        // Act
        var result = await guard.GuardAsync(context, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task ShouldDeferValidationGivenMalformedSlug()
    {
        // Arrange
        await using var fixture = new StoreFixture();
        var guard = new RegisterTenantSlugAvailabilityGuard(fixture.Repository);
        var context = Context(new RegisterTenant(Uuid.CreateVersion4(), "Acme", "!!"));

        // Act
        var result = await guard.GuardAsync(context, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task ShouldReachOriginalOwnerGivenRetryAfterInitialSlugWasLost()
    {
        // Arrange
        await using var fixture = new StoreFixture();
        var request = new RegisterTenant(Uuid.CreateVersion4(), "Company", "company");
        var tenant = new Tenant(request.TenantId);
        Assert.True(tenant.Register(Uuid.CreateVersion4(), request.Name, request.Slug, creatorIsAdministrator: true).IsSuccess);
        Assert.True(tenant.RejectSlug(request.Slug).IsSuccess);
        await fixture.Repository.SaveAsync(tenant, new RequestDispatchContext(RequestActor.System), CancellationToken.None);
        var occupied = new TenantSlug(request.Slug);
        Assert.True(occupied.Register(Uuid.CreateVersion4()).IsSuccess);
        await fixture.Repository.SaveAsync(occupied, new RequestDispatchContext(RequestActor.System), CancellationToken.None);
        var guard = new RegisterTenantSlugAvailabilityGuard(fixture.Repository);

        // Act
        var result = await guard.GuardAsync(Context(request), CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
    }

    static RequestContext<RegisterTenant> Context(RegisterTenant request) =>
        new(request, new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("iss", "bdgrz"), new Claim("sub", Uuid.CreateVersion4().ToString())], "BdgrzSession")));
}
