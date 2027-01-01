using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Contracts;
using Badger.Features.AuditPackages.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Operations.Rules;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Applications.Authorizers;
namespace Badger.Features.Applications.Services;

static class ApplicationActor
{
    public static (Uuid MemberId, string Display) From<T>(IRequestContext<T> context)
        where T : IRequestBase
    {
        var userId = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var subject)
            ? subject
            : throw new InvalidOperationException("ApplicationInventoryAuthorizer must reject this actor.");
        var tenantId = ((IApplicationInventoryRequest)context.Request).TenantId;
        return (RbacIds.Member(tenantId, userId),
            UserIdentityClaims.BdgrzDisplay(context.Actor, userId));
    }
}
