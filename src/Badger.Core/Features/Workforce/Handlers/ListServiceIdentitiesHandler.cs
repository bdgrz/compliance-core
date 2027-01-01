using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Workforce.Services;
using Badger.Features.Workforce.Models;
using Badger.Features.Workforce.Queries;
using Badger.Features.Workforce.Readers;
namespace Badger.Features.Workforce.Handlers;

public sealed class ListServiceIdentitiesHandler(IServiceIdentityDirectoryReader directory,
    ServiceIdentityReadConsistency consistency, ServiceIdentityOwnership ownership)
    : IRequestHandler<ListServiceIdentities, Page<ServiceIdentityView>>
{
    public async ValueTask<Result<Page<ServiceIdentityView>>> HandleAsync(
        IRequestContext<ListServiceIdentities> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.Limit is < 1 or > 200)
            return Result<Page<ServiceIdentityView>>.Failure(new RequestError(
                RequestErrorKind.Validation,
                "The service identity list limit must be between 1 and 200."));
        var ready = await consistency.EnsureListCaughtUpAsync(request.TenantId, ct)
            .ConfigureAwait(false);
        if (!ready.IsSuccess)
            return Result<Page<ServiceIdentityView>>.Failure(ready.Error);
        Page<ServiceIdentityView> page;
        try
        {
            page = await directory.ListAsync(request.TenantId, request.Limit ?? 50,
                request.Cursor, ct).ConfigureAwait(false);
        }
        catch (WorkforceDirectoryQueryException)
        {
            return Result<Page<ServiceIdentityView>>.Failure(new RequestError(
                RequestErrorKind.Validation, "The service identity cursor is invalid."));
        }
        if (page.Items.Any(item => item.TenantId != request.TenantId))
            return Result<Page<ServiceIdentityView>>.Failure(new RequestError(
                RequestErrorKind.NotFound, "The service identities were not found."));
        var evaluated = await ownership.EvaluateAsync(request.TenantId, page.Items, ct)
            .ConfigureAwait(false);
        if (!evaluated.IsSuccess)
            return Result<Page<ServiceIdentityView>>.Failure(evaluated.Error);
        return Result<Page<ServiceIdentityView>>.Success(new Page<ServiceIdentityView>([.. evaluated.Value.Where(item => request.UnownedOnly != true || item.Unowned).ToArray()],
            page.NextCursor));
    }
}
