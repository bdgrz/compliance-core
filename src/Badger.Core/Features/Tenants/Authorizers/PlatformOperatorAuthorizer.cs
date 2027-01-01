using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
namespace Badger.Features.Tenants.Authorizers;

/// <summary>Only a current platform operator may use platform-scoped operations.</summary>
sealed class PlatformOperatorAuthorizer(IPlatformOperatorAccess operators) : IRequestAuthorizer<IPlatformOperatorRequest>
{
    public async ValueTask<Result> AuthorizeAsync(IRequestContext<IPlatformOperatorRequest> context, CancellationToken ct)
    {
        if (RequestActor.IsSystem(context.Actor))
            return Result.Success;
        if (!UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            return Result.Failure(new RequestError(
                RequestErrorKind.Unauthorized, "Platform operations require a Bdgrz user identity."));

        return await operators.IsOperatorAsync(userId, ct).ConfigureAwait(false)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "The actor is not a platform operator."));
    }
}
