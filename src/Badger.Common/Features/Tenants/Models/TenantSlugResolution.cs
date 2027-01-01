using Cntryl.Portia;
namespace Badger.Features.Tenants.Models;

public sealed record TenantSlugResolution(Uuid TenantId, string CurrentSlug, bool Redirect);
