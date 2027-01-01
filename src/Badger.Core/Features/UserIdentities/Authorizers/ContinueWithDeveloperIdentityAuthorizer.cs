using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.UserIdentities.Commands;
namespace Badger.Features.UserIdentities.Authorizers;

/// <summary>Allows developer identity continuation only while developer authentication is enabled.</summary>
sealed class ContinueWithDeveloperIdentityAuthorizer(DeveloperUserRegistration developerRegistration)
    : IRequestAuthorizer<ContinueWithDeveloperIdentity>
{
    public ValueTask<Result> AuthorizeAsync(
        IRequestContext<ContinueWithDeveloperIdentity> context,
        CancellationToken ct) =>
        ValueTask.FromResult(developerRegistration.Enabled
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Developer identity is only available when developer authentication is enabled.")));
}
