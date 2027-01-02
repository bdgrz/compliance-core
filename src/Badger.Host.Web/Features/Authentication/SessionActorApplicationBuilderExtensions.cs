using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
namespace Badger.Features.Authentication;

static class SessionActorApplicationBuilderExtensions
{
    /// <summary>
    ///     Keeps only the browser session when a request also carries a provider token. Authorization already decides
    ///     by the session, and a recorded fact names exactly one actor. Routes that need the provider proof keep both.
    /// </summary>
    public static IApplicationBuilder UseSessionActor(this IApplicationBuilder app) => app.Use((context, next) =>
    {
        if (!RequiresProviderProof(context.GetEndpoint()))
            context.User = Select(context.User);
        return next(context);
    });

    static bool RequiresProviderProof(Endpoint? endpoint) => endpoint?.Metadata.GetOrderedMetadata<IAuthorizeData>()
        .Any(static data => data.Policy is ComplianceAuthorizationPolicies.OidcContinuation
            or ComplianceAuthorizationPolicies.IdentityLink) == true;

    static ClaimsPrincipal Select(ClaimsPrincipal user)
    {
        var authenticated = user.Identities.Where(static identity => identity.IsAuthenticated).ToArray();
        if (authenticated.Length < 2)
            return user;
        var sessions = authenticated.Where(static identity => identity.HasClaim("iss", BdgrzSessionTokens.Issuer)).ToArray();
        return sessions.Length == 1 ? new ClaimsPrincipal(sessions[0]) : user;
    }
}
