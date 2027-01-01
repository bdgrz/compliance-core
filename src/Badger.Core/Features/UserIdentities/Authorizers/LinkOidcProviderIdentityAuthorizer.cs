using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.UserIdentities.Commands;
using Badger.Features.UserIdentities.Handlers;
namespace Badger.Features.UserIdentities.Authorizers;

sealed class LinkOidcProviderIdentityAuthorizer : IRequestAuthorizer<LinkOidcProviderIdentity>
{
    public ValueTask<Result> AuthorizeAsync(IRequestContext<LinkOidcProviderIdentity> context,
        CancellationToken ct)
    {
        var allowed = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out _) &&
            OidcProviderClaims.TryGet(context.Actor, out _, out _, out _);
        return ValueTask.FromResult(allowed
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Unauthorized,
                "Linking an OIDC identity requires the current browser session and provider proof.")));
    }
}
