using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Providers.Aggregates;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Commands;
using Badger.Features.Work.Authorizers;
namespace Badger.Features.UserIdentities.Handlers;

public sealed class ContinueWithDeveloperIdentityHandler(
    UserIdentityContinuation continuation,
    DeveloperUserRegistration developerRegistration)
    : IRequestHandler<ContinueWithDeveloperIdentity, AuthenticatedUserIdentity>
{
    public ValueTask<Result<AuthenticatedUserIdentity>> HandleAsync(
        IRequestContext<ContinueWithDeveloperIdentity> context,
        CancellationToken ct)
    {
        if (!developerRegistration.Enabled)
        {
            return ValueTask.FromResult(Result<AuthenticatedUserIdentity>.Failure(new RequestError(
                RequestErrorKind.Validation,
                "Developer identity is only available when developer authentication is enabled.")));
        }

        if (!EmailAddresses.TryNormalize(context.Request.EmailAddress, out var normalizedEmail))
        {
            return ValueTask.FromResult(Result<AuthenticatedUserIdentity>.Failure(new RequestError(
                RequestErrorKind.Validation,
                "Enter a valid email address.")));
        }

        var identifier = Uuid.CreateVersion5(
            DeveloperUserRegistration.IdentifierNamespaceId,
            normalizedEmail).ToString();
        return continuation.ContinueAsync(
            DeveloperUserRegistration.Provider,
            identifier,
            normalizedEmail,
            UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId) ? userId : null,
            context,
            ct);
    }
}
