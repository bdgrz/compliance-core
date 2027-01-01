using Cntryl.Portia;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Tenants.Models;
namespace Badger.Features.Tenants.Readers;

/// <summary>Reads one tenant's materialized membership directory.</summary>
public interface ITenantMembershipDirectoryReader
{
    ValueTask<TenantMembershipView?> GetAsync(string tenantId, Uuid userId, CancellationToken ct = default);
    ValueTask<bool> IsMemberAsync(string tenantId, Uuid userId, CancellationToken ct = default);
    ValueTask<Page<TenantMembershipView>> ListAsync(Uuid tenantId, int limit, string? cursor,
        CancellationToken ct = default);
}
