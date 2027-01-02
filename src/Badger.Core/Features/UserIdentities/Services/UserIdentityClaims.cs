using System.Globalization;
using System.Security.Claims;
using Cntryl.Portia;
using Badger.Features.Work.Authorizers;
namespace Badger.Features.UserIdentities.Services;

static class UserIdentityClaims
{
    public static bool TryGetBdgrzSubject(ClaimsPrincipal actor, out Uuid userId)
    {
        userId = Uuid.Empty;
        return VerifiedIdentity.TryGetSession(actor, out _, out var subject) &&
            Uuid.TryParse(subject, CultureInfo.InvariantCulture, out userId) && userId != Uuid.Empty;
    }

    public static string BdgrzDisplay(ClaimsPrincipal actor, Uuid userId)
    {
        var email = VerifiedIdentity.TryGetSession(actor, out var identity, out _)
            ? identity.FindFirst("email")?.Value
            : null;
        return string.IsNullOrWhiteSpace(email) ? userId.ToString() : email;
    }
}
