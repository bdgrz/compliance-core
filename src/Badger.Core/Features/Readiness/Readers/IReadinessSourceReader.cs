using Cntryl.Portia;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
namespace Badger.Features.Readiness.Readers;

/// <summary>Reads the program-scoped source records the readiness rules evaluate.</summary>
public interface IReadinessSourceReader
{
    ValueTask<Result<ReadinessSourceSet>> ReadAsync(Uuid tenantId, Uuid programId,
        DateTimeOffset asOf, CancellationToken ct = default);
}
