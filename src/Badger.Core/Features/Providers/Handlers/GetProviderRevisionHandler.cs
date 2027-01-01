using Cntryl.Portia;
using Badger.Features.Providers.Services;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Queries;
namespace Badger.Features.Providers.Handlers;

public sealed class GetProviderRevisionHandler(ProviderReadConsistency consistency) : IRequestHandler<GetProviderRevision, ProviderView>
{
    public ValueTask<Result<ProviderView>> HandleAsync(IRequestContext<GetProviderRevision> context, CancellationToken ct) =>
        consistency.GetRevisionAsync(context.Request.TenantId, context.Request.ProviderId, context.Request.Revision, ct);
}
