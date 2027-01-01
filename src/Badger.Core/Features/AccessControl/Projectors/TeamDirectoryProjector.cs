using Cntryl.Portia;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Projections;
namespace Badger.Features.AccessControl.Projectors;

public sealed partial class TeamDirectoryProjector(ITeamDirectoryProjection projection)
    : IProjector,
      IProjectorHandler<TeamDefined>,
      IProjectorHandler<TeamDeleted>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<TeamDefined> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<TeamDeleted> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
