using Cntryl.Portia;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Criteria.Models;
using Badger.Features.Criteria.Readers;
namespace Badger.Tests.Features.Criteria.Tests;

sealed class EmptyCriteriaTextOverlayReader : ICriteriaTextOverlayReader
{
    public ValueTask<Result<Criterion>> ApplyAsync(Uuid tenantId, Criterion entry, bool isExport,
        CancellationToken ct) => ValueTask.FromResult(Result<Criterion>.Success(entry));

    public ValueTask<Result<IReadOnlyList<Criterion>>> ApplyPageAsync(Uuid tenantId,
        IReadOnlyList<Criterion> entries, bool isExport, CancellationToken ct) =>
        ValueTask.FromResult(Result<IReadOnlyList<Criterion>>.Success(entries));
}
