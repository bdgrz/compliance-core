using Cntryl.Portia;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Projections;
namespace Badger.Features.AccessControl.Projectors;

public sealed partial class RoleDirectoryProjector(IRoleDirectoryProjection projection)
    : IProjector,
      IProjectorHandler<RoleDefined>,
      IProjectorHandler<RoleRenamed>,
      IProjectorHandler<RoleDeleted>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<RoleDefined> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<RoleRenamed> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<RoleDeleted> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
