using System.Security.Claims;
using Badger.Features.AccessControl.Models;
using Badger.Features.Operations.History;
using Badger.Features.Work.Authorizers;
namespace Badger.Features.UserIdentities.Services;

static class OidcProviderClaims
{
    public static bool TryGet(ClaimsPrincipal actor, out string provider,
        out string identifier, out string? emailAddress)
        => TryGet(actor, out provider, out identifier, out emailAddress, out _);

    public static bool TryGet(ClaimsPrincipal actor, out string provider,
        out string identifier, out string? emailAddress, out string? displayName)
    {
        var selected = VerifiedIdentity.TryGetProvider(actor, out var identity, out provider, out identifier);
        displayName = identity?.FindFirst("name")?.Value ?? identity?.FindFirst(ClaimTypes.Name)?.Value;
        var assertedEmail = identity?.FindFirst("email")?.Value;
        emailAddress = EmailAddresses.TryNormalize(assertedEmail, out var normalizedEmail)
            ? normalizedEmail
            : null;
        return selected;
    }
}
