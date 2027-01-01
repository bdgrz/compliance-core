using Cntryl.Portia;
using Badger.Features.Providers.Services;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Queries;
namespace Badger.Features.Providers.Handlers;

public sealed class GetProviderHandler(ProviderReadConsistency consistency) : IRequestHandler<GetProvider, ProviderView>
{
    public ValueTask<Result<ProviderView>> HandleAsync(IRequestContext<GetProvider> context, CancellationToken ct) =>
        consistency.GetAsync(context.Request.TenantId, context.Request.ProviderId, context.Request.MinimumRevision, ct);
}
