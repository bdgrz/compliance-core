using Cntryl.Portia;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.UserIdentities.Readers;

public interface IUserIdentityDirectoryReader
{
    ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(CancellationToken ct = default);

    ValueTask<UserIdentityDirectoryPage> ListAsync(Uuid userId, int limit,
        string? cursor, CancellationToken ct = default);
}
