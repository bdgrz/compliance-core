using Cntryl.Portia;
using Badger.Features.Responsibilities.Contracts;
using Badger.Features.Responsibilities.Events;
namespace Badger.Features.Responsibilities.Projectors;

public sealed partial class MemberResponsibilityProjector(IMemberResponsibilityProjection projection)
    : IProjector,
      IProjectorHandler<ResponsibilityAssigned>, IProjectorHandler<ResponsibilityRevoked>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<ResponsibilityAssigned> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ResponsibilityRevoked> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
