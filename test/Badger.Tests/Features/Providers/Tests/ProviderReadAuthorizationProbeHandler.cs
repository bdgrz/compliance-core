using Cntryl.Portia;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Features.AccessControl.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Queries;
namespace Badger.Tests.Features.Providers.Tests;

sealed class ProviderReadAuthorizationProbeHandler : IRequestHandler<GetProvider, ProviderView>
{
    public ValueTask<Result<ProviderView>> HandleAsync(IRequestContext<GetProvider> context, CancellationToken ct) =>
        ValueTask.FromResult(Result<ProviderView>.Success(new ProviderView(context.Request.TenantId,
            context.Request.ProviderId, 1, new ProviderContent("Provider", "Supplier"), "manual", "active", [],
            ActorReference.ForSystemProcess("probe", "Probe"), DateTimeOffset.UtcNow)));
}
