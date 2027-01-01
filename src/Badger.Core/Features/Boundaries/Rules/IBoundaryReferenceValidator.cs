using Cntryl.Portia;
using Badger.Features.Boundaries.Models;
namespace Badger.Features.Boundaries.Rules;

public interface IBoundaryReferenceValidator
{
    ValueTask<Result> ValidateAsync(Uuid tenantId, Uuid programId, BoundaryContent content,
        CancellationToken ct = default);
}
