using Cntryl.Portia;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.UserIdentities.Events;
using Badger.Features.UserIdentities.Projections;
namespace Badger.Features.UserIdentities.Projectors;

public sealed partial class IdentityDirectoryProjector(IUserIdentityDirectoryProjection projection)
    : IProjector,
      IProjectorHandler<UserIdentityRegistered>,
      IProjectorHandler<UserIdentityAuthenticated>,
      IProjectorHandler<UserIdentityRevoked>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<UserIdentityRegistered> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<UserIdentityAuthenticated> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<UserIdentityRevoked> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
