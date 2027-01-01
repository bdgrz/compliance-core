using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Tenants.Commands;
namespace Badger.Features.Tenants.Authorizers;

sealed class ResolveMyTenantSlugAuthorizer : IRequestAuthorizer<ResolveMyTenantSlug>
{
    public ValueTask<Result> AuthorizeAsync(IRequestContext<ResolveMyTenantSlug> context,
        CancellationToken ct) =>
        ValueTask.FromResult(UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out _)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Unauthorized,
                "Slug resolution requires a Bdgrz user identity.")));
}
