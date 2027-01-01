using Cntryl.Portia;
namespace Badger.Features.UserIdentities.Readers;

public interface IPlatformUserDirectoryReader
{
    ValueTask<bool> ExistsAsync(Uuid userId, CancellationToken ct = default);
}
