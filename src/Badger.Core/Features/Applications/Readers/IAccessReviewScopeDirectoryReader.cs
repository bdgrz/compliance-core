using Cntryl.Portia;
using Badger.Features.Applications.Models;
namespace Badger.Features.Applications.Readers;

public interface IAccessReviewScopeDirectoryReader
{
    ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
        CancellationToken ct = default);
    ValueTask<AccessReviewScopeRecord?> GetAsync(Uuid tenantId, Uuid systemInstanceId,
        CancellationToken ct = default);
}
