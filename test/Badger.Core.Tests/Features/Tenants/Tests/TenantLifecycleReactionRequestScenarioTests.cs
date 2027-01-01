using System.Security.Claims;
using Badger.Execution.Persistence;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Commands;
using Badger.Features.Tenants.Handlers;
namespace Badger.Tests.Features.Tenants.Tests;

public sealed class TenantLifecycleReactionRequestScenarioTests
{
    [Fact]
    public async Task ShouldDenyRequestGivenNonSystemActor()
    {
        // Arrange
        await using var provider = BuildProvider();
        var actor = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("iss", "bdgrz"), new Claim("sub", Uuid.CreateVersion4().ToString())], "BdgrzSession"));

        await RequestScenario.For(provider)
            .GivenActor(actor)
            // Act
            .When(new RegisterTenantSlug(Uuid.CreateVersion4(), Uuid.CreateVersion4(), "acme"), TestContext.Current.CancellationToken)
            // Assert
            .ExpectDenied(RequestErrorKind.Forbidden)
            .ExpectNotHandled();
    }

    [Fact]
    public async Task ShouldHandleRequestGivenSystemActor()
    {
        // Arrange
        await using var provider = BuildProvider();

        await RequestScenario.For(provider)
            .GivenActor(RequestActor.System)
            // Act
            .When(new RegisterTenantSlug(Uuid.CreateVersion4(), Uuid.CreateVersion4(), "acme"), TestContext.Current.CancellationToken)
            // Assert
            .ExpectAuthorized()
            .ExpectHandled()
            .ExpectSuccess();
    }

    static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(new InMemoryEventStore());
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IImmutableContentStore>(new FitzKvImmutableContentStore(
            new PersistenceKvClient(new InMemoryKvClient())));
        services.AddScoped<NativeOperationExecutor>();
        services.AddPortia()
            .AddRequestHandler<RegisterTenantSlugHandler>()
            .AddRequestAuthorizer<TenantLifecycleReactionAuthorizer>();
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }
}
