using Cntryl.Portia;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Features.Tenants.History;

sealed class EventSourcedTenantActivity(IAggregateReader reader) : ITenantActivity
{
    public async ValueTask<bool> IsActiveAsync(Uuid tenantId, CancellationToken ct = default)
    {
        var tenant = await reader.HydrateAsync(new Tenant(tenantId), ct).ConfigureAwait(false);
        return tenant.IsActive;
    }
}
