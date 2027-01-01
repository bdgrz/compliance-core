using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Providers.Projections;
using Badger.Features.Tenants.Commands;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Readers;
using Badger.Features.Work.Authorizers;
namespace Badger.Features.Tenants.Authorizers;

sealed class AcceptTenantInvitationAuthorizer(IEmailAddressDirectoryReader emails)
    : IRequestAuthorizer<AcceptTenantInvitation>
{
    public async ValueTask<Result> AuthorizeAsync(
        IRequestContext<AcceptTenantInvitation> context, CancellationToken ct)
    {
        if (context.Request.InvitationId == Uuid.Empty || context.Request.TenantId == Uuid.Empty)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "An invitation id and tenant are required."));
        if (!UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            return Result.Failure(new RequestError(RequestErrorKind.Unauthorized,
                "Invitation acceptance requires a Bdgrz user identity."));
        if (!EmailAddresses.TryNormalize(context.Request.EmailAddress, out var normalized))
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "Enter a valid email address."));

        var address = await emails.GetAsync(normalized, ct).ConfigureAwait(false);
        return address?.UserId == userId && address.Verified
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Verify the invited email address before accepting."));
    }
}
