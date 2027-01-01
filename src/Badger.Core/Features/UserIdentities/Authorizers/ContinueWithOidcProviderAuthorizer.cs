using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.UserIdentities.Commands;
using Badger.Features.UserIdentities.Handlers;
namespace Badger.Features.UserIdentities.Authorizers;

/// <summary>Requires an authenticated external provider identity before continuing an OIDC session.</summary>
sealed class ContinueWithOidcProviderAuthorizer : IRequestAuthorizer<ContinueWithOidcProvider>
{
    public ValueTask<Result> AuthorizeAsync(
        IRequestContext<ContinueWithOidcProvider> context,
        CancellationToken ct) =>
        ValueTask.FromResult(OidcProviderClaims.TryGet(context.Actor, out _, out _, out _)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Unauthorized,
                "An authenticated OIDC issuer and subject are required.")));
}
