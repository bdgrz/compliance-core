using Cntryl.Portia;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Projections;
namespace Badger.Features.AccessControl.Projectors;

public sealed partial class TeamMemberDirectoryProjector(ITeamMemberDirectoryProjection projection)
    : IProjector,
      IProjectorHandler<TeamMemberAssigned>,
      IProjectorHandler<TeamMemberRemoved>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<TeamMemberAssigned> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<TeamMemberRemoved> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
