using Cntryl.Portia;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Queries;
using Badger.Features.UserIdentities.Readers;
using Badger.Features.Work.Authorizers;
namespace Badger.Features.UserIdentities.Handlers;

public sealed class GetEmailAddressHandler(IEmailAddressDirectoryReader directory)
    : IRequestHandler<GetEmailAddress, EmailAddressView>
{
    public async ValueTask<Result<EmailAddressView>> HandleAsync(
        IRequestContext<GetEmailAddress> context, CancellationToken ct)
    {
        if (!EmailAddresses.TryNormalize(context.Request.EmailAddress, out var normalized))
            return Result<EmailAddressView>.Failure(new RequestError(RequestErrorKind.Validation,
                "Enter a valid email address."));

        var address = await directory.GetAsync(normalized, ct).ConfigureAwait(false);
        return address is not null && address.UserId == context.Request.UserId
            ? Result<EmailAddressView>.Success(address)
            : Result<EmailAddressView>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The email address was not found."));
    }
}
