using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Queries;
using Badger.Features.UserIdentities.Readers;
using Badger.Features.Work.Authorizers;
namespace Badger.Features.UserIdentities.Handlers;

public sealed class ListEmailAddressesHandler(IEmailAddressDirectoryReader directory)
    : IRequestHandler<ListEmailAddresses, Page<EmailAddressView>>
{
    public async ValueTask<Result<Page<EmailAddressView>>> HandleAsync(
        IRequestContext<ListEmailAddresses> context, CancellationToken ct)
    {
        if (context.Request.Limit is < 1 or > 200)
            return Result<Page<EmailAddressView>>.Failure(new RequestError(RequestErrorKind.Validation,
                "Limit must be between 1 and 200."));

        try
        {
            return Result<Page<EmailAddressView>>.Success(await directory.ListAsync(
                context.Request.UserId, context.Request.Limit, context.Request.Cursor, ct).ConfigureAwait(false));
        }
        catch (KvDirectoryQueryException)
        {
            return Result<Page<EmailAddressView>>.Failure(new RequestError(RequestErrorKind.Validation,
                "The email address cursor is invalid."));
        }
    }
}
