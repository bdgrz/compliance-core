using System.Security.Claims;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.AccessControl.Services;

static class RbacOperationActor
{
    public static ActorAttribution From(ClaimsPrincipal principal)
    {
        var identity = principal.Identities.FirstOrDefault(item => item.IsAuthenticated);
        var subject = identity?.FindFirst(ClaimTypes.NameIdentifier) ?? identity?.FindFirst("sub");
        return subject is null || string.IsNullOrWhiteSpace(subject.Value) || string.IsNullOrWhiteSpace(subject.Issuer)
            ? throw new InvalidOperationException("RBAC authorization must establish a stable actor.")
            : new ActorAttribution(subject.Value, subject.Issuer);
    }
}
