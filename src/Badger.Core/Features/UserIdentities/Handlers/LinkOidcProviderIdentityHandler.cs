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
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Authorizers;
using Badger.Features.UserIdentities.Commands;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.UserIdentities.Handlers;

public sealed class LinkOidcProviderIdentityHandler(IAggregateExecutor executor)
    : IRequestHandler<LinkOidcProviderIdentity, AuthenticatedUserIdentity>
{
    public ValueTask<Result<AuthenticatedUserIdentity>> HandleAsync(
        IRequestContext<LinkOidcProviderIdentity> context, CancellationToken ct)
    {
        if (!UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId) ||
            !OidcProviderClaims.TryGet(context.Actor, out var provider, out var identifier,
                out var emailAddress))
            return ValueTask.FromResult(Result<AuthenticatedUserIdentity>.Failure(
                new RequestError(RequestErrorKind.Unauthorized,
                    "Linking an OIDC identity requires the current browser session and provider proof.")));

        return executor.ExecuteAsync(new UserIdentity(provider, identifier),
            identity => AggregateOutcome.CommitOnSuccess(identity.Register(userId, emailAddress)),
            SelectedActorContext.ForSession(context), ct);
    }
}
