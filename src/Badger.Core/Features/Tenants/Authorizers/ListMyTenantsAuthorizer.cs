using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Tenants.Queries;
namespace Badger.Features.Tenants.Authorizers;

/// <summary>Listing the caller's own tenants requires an actor carrying a Bdgrz user identity.</summary>
sealed class ListMyTenantsAuthorizer : IRequestAuthorizer<ListMyTenants>
{
    public ValueTask<Result> AuthorizeAsync(IRequestContext<ListMyTenants> context, CancellationToken ct) =>
        ValueTask.FromResult(UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out _)
            ? Result.Success
            : Result.Failure(new RequestError(
                RequestErrorKind.Unauthorized,
                "Listing tenant memberships requires a Bdgrz user identity.")));
}
