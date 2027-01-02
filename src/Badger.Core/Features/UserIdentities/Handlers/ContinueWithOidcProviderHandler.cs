using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.UserIdentities.Authorizers;
using Badger.Features.UserIdentities.Commands;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.UserIdentities.Handlers;

public sealed class ContinueWithOidcProviderHandler(UserIdentityContinuation continuation)
    : IRequestHandler<ContinueWithOidcProvider, AuthenticatedUserIdentity>
{
    public ValueTask<Result<AuthenticatedUserIdentity>> HandleAsync(
        IRequestContext<ContinueWithOidcProvider> context,
        CancellationToken ct)
    {
        if (!OidcProviderClaims.TryGet(context.Actor, out var provider,
                out var identifier, out var emailAddress, out var displayName))
        {
            return ValueTask.FromResult(Result<AuthenticatedUserIdentity>.Failure(new RequestError(
                RequestErrorKind.Unauthorized,
                "An authenticated OIDC issuer and subject are required.")));
        }

        return continuation.ContinueAsync(
            provider,
            identifier,
            emailAddress,
            // An existing session is not consent to link a second external identity.
            // Identity linking needs its own reviewed, authorized request.
            existingUserId: null,
            SelectedActorContext.ForProvider(context),
            ct, observeProfile: true, displayName);
    }
}
