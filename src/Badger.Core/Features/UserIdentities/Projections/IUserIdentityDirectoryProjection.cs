using Cntryl.Portia;
using Badger.Features.UserIdentities.Events;
namespace Badger.Features.UserIdentities.Projections;

public interface IUserIdentityDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(UserIdentityRegistered registered, CancellationToken ct = default);

    ValueTask ApplyAsync(UserIdentityAuthenticated authenticated, CancellationToken ct = default);

    ValueTask ApplyAsync(UserIdentityRevoked revoked, CancellationToken ct = default);
}
