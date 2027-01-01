using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Providers.Rules;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Aggregates;
namespace Badger.Features.MethodologyTemplates.Services;

static class MethodologyTemplateCommandActor
{
    public static (Uuid MemberId, string Display) For<TRequest>(IRequestContext<TRequest> context,
        Uuid tenantId) where TRequest : IRequestBase
    {
        if (!UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId) ||
            RequestActor.IsSystem(context.Actor))
            throw new InvalidOperationException("The request authorizer must require a personal Bdgrz user.");

        return (RbacIds.Member(tenantId, userId), UserIdentityClaims.BdgrzDisplay(context.Actor, userId));
    }
}
