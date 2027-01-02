using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
namespace Badger.Features.UserIdentities.Services;

/// <summary>Selects one caller identity and refuses one whose issuer or subject is ambiguous.</summary>
static class VerifiedIdentity
{
    const string BdgrzIssuer = "bdgrz";

    /// <summary>Selects the only Badger session identity.</summary>
    public static bool TryGetSession(ClaimsPrincipal actor, [NotNullWhen(true)] out ClaimsIdentity? identity,
        out string subject) => TryGet(actor, session: true, out identity, out _, out subject);

    /// <summary>Selects the only external provider identity.</summary>
    public static bool TryGetProvider(ClaimsPrincipal actor, [NotNullWhen(true)] out ClaimsIdentity? identity,
        out string issuer, out string subject) => TryGet(actor, session: false, out identity, out issuer, out subject);

    static bool TryGet(ClaimsPrincipal actor, bool session, [NotNullWhen(true)] out ClaimsIdentity? identity,
        out string issuer, out string subject)
    {
        identity = null;
        issuer = string.Empty;
        subject = string.Empty;
        var candidates = actor.Identities.Where(candidate => candidate.IsAuthenticated &&
            candidate.HasClaim(static claim => claim.Type == "iss" && !string.IsNullOrWhiteSpace(claim.Value)) &&
            candidate.HasClaim("iss", BdgrzIssuer) == session).Take(2).ToArray();
        if (candidates.Length != 1 || !TrySingle(candidates[0].FindAll("iss"), out var issued) ||
            !TrySingle(candidates[0].FindAll(static claim => claim.Type is "sub" or ClaimTypes.NameIdentifier),
                out var named) ||
            // A claim minted without an issuer carries the framework default; any other mismatch is foreign.
            named.Issuer != issued.Value && named.Issuer != ClaimsIdentity.DefaultIssuer)
            return false;

        identity = candidates[0];
        issuer = issued.Value.Trim();
        subject = named.Value.Trim();
        return true;
    }

    static bool TrySingle(IEnumerable<Claim> claims, [NotNullWhen(true)] out Claim? single)
    {
        single = null;
        foreach (var claim in claims)
        {
            if (string.IsNullOrWhiteSpace(claim.Value) ||
                single is not null && (claim.Value != single.Value || claim.Issuer != single.Issuer))
                return false;
            single = claim;
        }

        return single is not null;
    }
}
