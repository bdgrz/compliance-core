using Cntryl.Portia;
using Badger.Features.Criteria.Models;
namespace Badger.Features.Criteria.Readers;

public interface ICriteriaTextOverlayReader
{
    ValueTask<Result<Criterion>> ApplyAsync(Uuid tenantId, Criterion entry, bool isExport,
        CancellationToken ct);

    ValueTask<Result<IReadOnlyList<Criterion>>> ApplyPageAsync(Uuid tenantId,
        IReadOnlyList<Criterion> entries, bool isExport, CancellationToken ct);
}
