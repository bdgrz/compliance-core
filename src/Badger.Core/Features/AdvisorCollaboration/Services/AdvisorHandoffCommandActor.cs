using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AdvisorCollaboration.Services;

static class AdvisorHandoffCommandActor
{
    public static bool TryGet<TRequest>(IRequestContext<TRequest> context, Uuid tenantId,
        out ActorReference actor) where TRequest : IRequestBase
    {
        actor = null!;
        if (context.Invocation is not HttpInvocation || RequestActor.IsSystem(context.Actor) ||
            tenantId == Uuid.Empty || !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            return false;

        actor = ActorReference.ForMember(RbacIds.Member(tenantId, userId),
            UserIdentityClaims.BdgrzDisplay(context.Actor, userId));
        return true;
    }
}
