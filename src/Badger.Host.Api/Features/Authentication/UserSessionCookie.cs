using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.Authentication;

/// <summary>Issues the Bdgrz browser session cookie for a successful identity continuation.</summary>
static class UserSessionCookie
{
    public static IResult? Issue(
        HttpContext http,
        Result<AuthenticatedUserIdentity> result,
        BdgrzSessionTokens sessionTokens)
    {
        if (result.IsSuccess)
        {
            http.Response.Cookies.Append(
                BdgrzSessionTokens.CookieName,
                sessionTokens.Issue(result.Value.UserIdentityId, result.Value.UserId,
                    result.Value.EmailAddress, DateTimeOffset.UtcNow),
                new CookieOptions
                {
                    HttpOnly = true,
                    IsEssential = true,
                    MaxAge = TimeSpan.FromHours(12),
                    SameSite = SameSiteMode.Lax,
                    Secure = http.Request.IsHttps,
                });
        }

        return null;
    }

    /// <summary>Clears the Bdgrz browser session cookie, ending the session immediately.</summary>
    public static void Clear(HttpContext http) =>
        http.Response.Cookies.Delete(
            BdgrzSessionTokens.CookieName,
            new CookieOptions
            {
                HttpOnly = true,
                IsEssential = true,
                SameSite = SameSiteMode.Lax,
                Secure = http.Request.IsHttps,
            });
}
