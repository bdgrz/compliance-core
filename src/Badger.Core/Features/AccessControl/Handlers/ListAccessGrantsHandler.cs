using Cntryl.Portia;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Queries;
namespace Badger.Features.AccessControl.Handlers;

public sealed class ListAccessGrantsHandler(IAccessGrantDirectory grants)
    : IRequestHandler<ListAccessGrants, AccessGrantSetView>
{
    public async ValueTask<Result<AccessGrantSetView>> HandleAsync(
        IRequestContext<ListAccessGrants> context, CancellationToken ct) =>
        Result<AccessGrantSetView>.Success(await grants.ListAsync(context.Request.TenantId, ct)
            .ConfigureAwait(false));
}
