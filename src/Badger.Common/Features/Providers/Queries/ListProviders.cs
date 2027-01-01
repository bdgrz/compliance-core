using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Providers.Contracts;
using Badger.Features.Providers.Models;
namespace Badger.Features.Providers.Queries;

[Discriminator("bdgrz.providers.list", 1)]
public sealed record ListProviders(Uuid TenantId, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<ProviderView>>, IProviderRequest, ICallable;
