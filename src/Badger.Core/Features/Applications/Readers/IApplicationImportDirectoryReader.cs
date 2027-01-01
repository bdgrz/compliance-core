using Cntryl.Portia;
using Badger.Features.Applications.Models;
namespace Badger.Features.Applications.Readers;

public interface IApplicationImportDirectoryReader
{
    ValueTask<ApplicationImportView?> GetAsync(Uuid tenantId, Uuid batchId,
        CancellationToken ct = default);
    ValueTask<Page<ApplicationImportRowView>> ListRowsAsync(Uuid tenantId, Uuid batchId,
        int limit, string? cursor, CancellationToken ct = default);
}
