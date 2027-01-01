using System.Security.Claims;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.UserIdentities.Services;
using Badger.Features.UserIdentities.Authorizers;
using Badger.Features.UserIdentities.Commands;
using Badger.Features.UserIdentities.Handlers;
namespace Badger.Tests.Features.UserIdentities.Tests;

public sealed class ContinueWithOidcProviderRequestScenarioTests
{
    [Fact]
    public async Task ShouldDenyRequestGivenActorWithoutOidcProviderProof()
    {
        // Arrange
        await using var provider = BuildProvider();

        await RequestScenario.For(provider)
            .GivenActor(RequestActor.Anonymous)
            // Act
            .When(new ContinueWithOidcProvider(), TestContext.Current.CancellationToken)
            // Assert
            .ExpectDenied(RequestErrorKind.Unauthorized)
            .ExpectNotHandled();
    }

    [Fact]
    public async Task ShouldHandleRequestGivenActorWithOidcProviderProof()
    {
        // Arrange
        await using var provider = BuildProvider();
        var actor = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("iss", "https://issuer.example/"), new Claim("sub", "provider-subject")], "oidc"));

        await RequestScenario.For(provider)
            .GivenActor(actor)
            // Act
            .When(new ContinueWithOidcProvider(), TestContext.Current.CancellationToken)
            // Assert
            .ExpectAuthorized()
            .ExpectHandled()
            .ExpectSuccess();
    }

    static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(new InMemoryEventStore());
        services.AddScoped<UserIdentityContinuation>();
        services.AddPortia()
            .AddRequestHandler<ContinueWithOidcProviderHandler>()
            .AddRequestAuthorizer<ContinueWithOidcProviderAuthorizer>();
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }
}
