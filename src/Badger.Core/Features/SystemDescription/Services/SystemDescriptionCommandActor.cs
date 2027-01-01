using System.Security.Claims;
using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.SystemDescription.Services;

static class SystemDescriptionCommandActor
{
    public static bool TryGet(ClaimsPrincipal principal, Uuid tenantId, out Uuid memberId,
        out string display)
    {
        memberId = Uuid.Empty;
        display = string.Empty;
        if (tenantId == Uuid.Empty ||
            !UserIdentityClaims.TryGetBdgrzSubject(principal, out var userId))
            return false;
        display = UserIdentityClaims.BdgrzDisplay(principal, userId);
        if (string.IsNullOrWhiteSpace(display))
            return false;
        memberId = RbacIds.Member(tenantId, userId);
        return true;
    }
}
