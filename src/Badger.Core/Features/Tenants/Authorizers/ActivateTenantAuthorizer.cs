using Cntryl.Portia;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Tenants.Commands;
namespace Badger.Features.Tenants.Authorizers;

sealed class ActivateTenantAuthorizer : IRequestAuthorizer<ActivateTenant>
{
    public ValueTask<Result> AuthorizeAsync(IRequestContext<ActivateTenant> context, CancellationToken ct) =>
        ValueTask.FromResult(RequestActor.IsSystem(context.Actor)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Only tenant bootstrap reactions may activate a tenant.")));
}
