using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Programs.Readers;
using Badger.Features.Tenants.Models;
namespace Badger.Features.Tenants.Readers;

/// <summary>Reads the materialized tenant directory.</summary>
public interface ITenantDirectoryReader
{
    ValueTask<TenantView?> GetAsync(Uuid tenantId, CancellationToken ct = default);
    ValueTask<Page<TenantView>> ListAsync(int limit, string? cursor, CancellationToken ct = default);
}
