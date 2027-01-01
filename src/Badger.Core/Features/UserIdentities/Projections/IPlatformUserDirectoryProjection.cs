using Cntryl.Portia;
using Badger.Features.UserIdentities.Events;
namespace Badger.Features.UserIdentities.Projections;

public interface IPlatformUserDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(UserIdentityRegistered registered, CancellationToken ct = default);
    ValueTask ApplyAsync(UserIdentityProfileObserved observed, CancellationToken ct = default);
}
