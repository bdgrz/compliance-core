using Badger.Features.Tenants.Models;
using Cntryl.Fitz.Extensions;

namespace Badger.Features.Tenants.Readers;

public interface IPlatformOperatorDirectoryReader
{
    ValueTask<Page<PlatformOperatorDirectoryEntry>> ListAsync(int limit, string? cursor,
        CancellationToken ct = default);
}
