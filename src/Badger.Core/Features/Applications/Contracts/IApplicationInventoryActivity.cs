using Cntryl.Portia;
using Badger.Features.Applications.Models;
namespace Badger.Features.Applications.Contracts;

public interface IApplicationInventoryActivity
{
    ValueTask<bool> IsDeclaredAsync(Uuid tenantId, Uuid applicationId,
        CancellationToken ct = default);

    ValueTask<SystemInstanceReferenceState> GetInstanceStateAsync(Uuid tenantId, Uuid instanceId,
        CancellationToken ct = default);
}
