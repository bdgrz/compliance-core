using Cntryl.Portia;
using Badger.Features.AuditPackages.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Operations.Rules;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Services;

static class FirmStaffOperator
{
    internal static ActorReference From<T>(IRequestContext<T> context) where T : IRequestBase
    {
        var userId = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var subject)
            ? subject : throw new InvalidOperationException("FirmStaffAdministrationAuthorizer must reject this actor.");
        return ActorReference.ForPlatformOperator(userId, UserIdentityClaims.BdgrzDisplay(context.Actor, userId));
    }
}
