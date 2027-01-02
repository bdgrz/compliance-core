using System.Security.Claims;
using Badger.Features.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Badger.Host.Api.Tests.Features.Authentication.Tests;

public sealed class SessionActorTests
{
    [Theory]
    [InlineData(ComplianceAuthorizationPolicies.ApiUser, 1)]
    [InlineData(ComplianceAuthorizationPolicies.OidcContinuation, 2)]
    [InlineData(ComplianceAuthorizationPolicies.IdentityLink, 2)]
    public async Task ShouldKeepProviderProofOnlyWhereRequiredGivenSessionAndProvider(string policy, int expected)
    {
        // Arrange
        var context = Context(policy, Identity("https://provider.example/", "external"), Identity("bdgrz", "member"));

        // Act
        var actor = await RunAsync(context);

        // Assert
        Assert.Equal(expected, actor.Identities.Count(identity => identity.IsAuthenticated));
        Assert.Contains(actor.Identities, identity => identity.HasClaim("sub", "member"));
    }

    [Fact]
    public async Task ShouldKeepProviderGivenNoSession()
    {
        // Arrange
        var context = Context(ComplianceAuthorizationPolicies.ApiUser, Identity("https://provider.example/", "external"));

        // Act
        var actor = await RunAsync(context);

        // Assert
        Assert.Equal("external", Assert.Single(actor.Identities).FindFirst("sub")?.Value);
    }

    [Fact]
    public async Task ShouldNotChooseASessionGivenTwoSessions()
    {
        // Arrange
        var context = Context(ComplianceAuthorizationPolicies.ApiUser, Identity("bdgrz", "one"), Identity("bdgrz", "two"));

        // Act
        var actor = await RunAsync(context);

        // Assert
        Assert.Equal(2, actor.Identities.Count());
    }

    static async Task<ClaimsPrincipal> RunAsync(HttpContext context)
    {
        await using var services = new ServiceCollection().BuildServiceProvider();
        var app = new ApplicationBuilder(services);
        app.UseSessionActor();
        app.Run(static _ => Task.CompletedTask);
        await app.Build()(context);
        return context.User;
    }

    static DefaultHttpContext Context(string policy, params ClaimsIdentity[] identities)
    {
        var context = new DefaultHttpContext { User = new ClaimsPrincipal(identities) };
        context.SetEndpoint(new Endpoint(static _ => Task.CompletedTask,
            new EndpointMetadataCollection(new AuthorizeAttribute(policy)), "test"));
        return context;
    }

    static ClaimsIdentity Identity(string issuer, string subject) =>
        new([new Claim("iss", issuer), new Claim("sub", subject)], "test");
}
