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
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Queries;
using Badger.Features.Tenants.Readers;
namespace Badger.Features.Tenants.Handlers;

public sealed class ListTenantsHandler(ITenantDirectoryReader directory)
    : IRequestHandler<ListTenants, Page<TenantView>>
{
    public async ValueTask<Result<Page<TenantView>>> HandleAsync(
        IRequestContext<ListTenants> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.Limit is < 1 or > 200)
            return Result<Page<TenantView>>.Failure(new RequestError(RequestErrorKind.Validation,
                "The platform tenant list limit must be between 1 and 200."));
        try
        {
            return Result<Page<TenantView>>.Success(await directory.ListAsync(request.Limit ?? 50,
                request.Cursor, ct).ConfigureAwait(false));
        }
        catch (KvDirectoryQueryException)
        {
            return Result<Page<TenantView>>.Failure(new RequestError(RequestErrorKind.Validation,
                "The platform tenant cursor is invalid."));
        }
    }
}
