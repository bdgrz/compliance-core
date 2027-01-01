using Cntryl.Portia;
using Badger.Features.Providers.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Providers.Models;
namespace Badger.Features.Providers.Queries;

[Discriminator("bdgrz.provider.revision.get", 1)]
public sealed record GetProviderRevision(Uuid TenantId, Uuid ProviderId, long Revision)
    : IReadOnlyRequest, IRequest<ProviderView>, IProviderRequest, ICallable;
