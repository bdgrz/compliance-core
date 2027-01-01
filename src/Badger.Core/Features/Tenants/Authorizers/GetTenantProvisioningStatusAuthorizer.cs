using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Queries;
namespace Badger.Features.Tenants.Authorizers;

sealed class GetTenantProvisioningStatusAuthorizer(IAggregateReader reader)
    : IRequestAuthorizer<GetTenantProvisioningStatus>
{
    public async ValueTask<Result> AuthorizeAsync(IRequestContext<GetTenantProvisioningStatus> context,
        CancellationToken ct)
    {
        if (RequestActor.IsSystem(context.Actor) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            return Result.Failure(new RequestError(RequestErrorKind.Unauthorized,
                "Tenant access requires a Bdgrz user identity."));

        var tenant = await reader.HydrateAsync(new Tenant(context.Request.TenantId), ct).ConfigureAwait(false);
        return tenant.WasRegisteredByCreator(userId)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.NotFound, "The tenant was not found."));
    }
}
