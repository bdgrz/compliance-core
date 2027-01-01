using Cntryl.Portia;
namespace Badger.Features.Tenants.Contracts;

public interface ITenantActivity
{
    ValueTask<bool> IsActiveAsync(Uuid tenantId, CancellationToken ct = default);
}
