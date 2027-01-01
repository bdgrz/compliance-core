using Cntryl.Portia;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Events;
namespace Badger.Features.AccessControl.Projectors;

public sealed partial class AccessGrantProjector(IAccessGrantProjection projection)
    : IProjector,
      IProjectorHandler<AccessGrantIssued>, IProjectorHandler<AccessGrantRevoked>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<AccessGrantIssued> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<AccessGrantRevoked> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
