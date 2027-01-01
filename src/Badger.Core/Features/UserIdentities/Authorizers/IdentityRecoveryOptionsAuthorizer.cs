using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.UserIdentities.Handlers;
using Badger.Features.UserIdentities.Queries;
namespace Badger.Features.UserIdentities.Authorizers;

sealed class IdentityRecoveryOptionsAuthorizer : IRequestAuthorizer<GetIdentityRecoveryOptions>
{
    public ValueTask<Result> AuthorizeAsync(
        IRequestContext<GetIdentityRecoveryOptions> context, CancellationToken ct)
    {
        _ = ct;
        return ValueTask.FromResult(OidcProviderClaims.TryGet(context.Actor,
            out _, out _, out _)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Unauthorized,
                "Identity recovery options require proof of a provider identity.")));
    }
}
