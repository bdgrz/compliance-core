using Cntryl.Portia;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Projections;
namespace Badger.Features.AccessControl.Projectors;

public sealed partial class RoleTeamDirectoryProjector(IRoleTeamDirectoryProjection projection)
    : IProjector,
      IProjectorHandler<TeamRoleAssigned>,
      IProjectorHandler<TeamRoleRemoved>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<TeamRoleAssigned> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<TeamRoleRemoved> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
