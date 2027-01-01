using System.Security.Claims;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Operations.Rules;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Work.Commands;
using Badger.Features.Workforce.Authorizers;
namespace Badger.Features.Workforce.Services;

static class WorkforceSourceComparisonAccess
{
    public static async ValueTask<Result> CheckAsync(IPermissionAuthorizer permissions, Uuid tenantId,
        ClaimsPrincipal actor, bool requiresRestrictedFields, CancellationToken ct)
    {
        if (!requiresRestrictedFields)
            return Result.Success;
        var userId = UserIdentityClaims.TryGetBdgrzSubject(actor, out var subject)
            ? subject : throw new InvalidOperationException("WorkforceAuthorizer must reject this actor.");
        var manager = await FieldRestrictions.ForActorAsync(permissions, tenantId, userId,
            FieldClasses.WorkforceManagerChain, ct).ConfigureAwait(false);
        var reason = await FieldRestrictions.ForActorAsync(permissions, tenantId, userId,
            FieldClasses.WorkforcePersonalDetails, ct).ConfigureAwait(false);
        return manager.CanRead && reason.CanRead
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Comparing work relationship source facts requires both restricted field read grants."));
    }
}
