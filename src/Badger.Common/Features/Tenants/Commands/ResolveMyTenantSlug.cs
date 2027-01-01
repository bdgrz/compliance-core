using Cntryl.Portia;
using Badger.Features.Tenants.Models;
namespace Badger.Features.Tenants.Commands;

[Discriminator("bdgrz.tenant-slug.resolve-mine", 1)]
public sealed record ResolveMyTenantSlug(string Slug) : IRequest<TenantSlugResolution>, ICallable, IReadOnlyRequest;
