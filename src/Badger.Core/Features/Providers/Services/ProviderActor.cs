using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Operations.Rules;
using Badger.Features.Providers.Contracts;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Models;
using Badger.Features.Providers.Authorizers;
namespace Badger.Features.Providers.Services;

static class ProviderActor
{
    public static ActorReference From<T>(IRequestContext<T> context) where T : IProviderRequest
    {
        var userId = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var subject) ? subject :
            throw new InvalidOperationException("ProviderAuthorizer must reject this actor.");
        return ActorReference.ForMember(RbacIds.Member(context.Request.TenantId, userId),
            UserIdentityClaims.BdgrzDisplay(context.Actor, userId));
    }
}
