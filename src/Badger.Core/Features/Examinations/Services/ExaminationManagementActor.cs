using System.Security.Claims;
using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Aggregates;
namespace Badger.Features.Examinations.Services;

static class ExaminationManagementActor
{
    public static bool TryGet(ClaimsPrincipal principal, RequestInvocation invocation,
        Uuid tenantId, out Uuid memberId, out string display)
    {
        memberId = Uuid.Empty;
        display = string.Empty;
        if (invocation is not HttpInvocation &&
            !StringComparer.Ordinal.Equals(invocation.TransportName, "mcp") ||
            RequestActor.IsSystem(principal) ||
            tenantId == Uuid.Empty || !UserIdentityClaims.TryGetBdgrzSubject(principal, out var userId))
            return false;
        memberId = RbacIds.Member(tenantId, userId);
        display = UserIdentityClaims.BdgrzDisplay(principal, userId);
        return memberId != Uuid.Empty && !string.IsNullOrWhiteSpace(display);
    }
}
