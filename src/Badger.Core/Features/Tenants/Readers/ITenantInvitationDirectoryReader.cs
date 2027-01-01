using Cntryl.Portia;
using Badger.Features.Tenants.Models;
namespace Badger.Features.Tenants.Readers;

public interface ITenantInvitationDirectoryReader
{
    ValueTask<TenantInvitationDirectoryEntry?> GetAsync(Uuid tenantId, string emailAddress,
        CancellationToken ct = default);
    ValueTask<Page<TenantInvitationDirectoryEntry>> ListAsync(Uuid tenantId, int limit,
        string? cursor, CancellationToken ct = default);
}
