using Cntryl.Portia;
using Badger.Features.Providers.Contracts;
using Badger.Features.Providers.Models;
namespace Badger.Features.Providers.Queries;

[Discriminator("bdgrz.provider.get", 1)]
public sealed record GetProvider(Uuid TenantId, Uuid ProviderId, long? MinimumRevision = null)
    : IReadOnlyRequest, IRequest<ProviderView>, IProviderRequest, ICallable;
