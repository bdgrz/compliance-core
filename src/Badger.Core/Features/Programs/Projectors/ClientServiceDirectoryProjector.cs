using Cntryl.Portia;
using Badger.Features.Programs.Events;
using Badger.Features.Programs.Projections;
namespace Badger.Features.Programs.Projectors;

public sealed partial class ClientServiceDirectoryProjector(IClientServiceDirectoryProjection projection)
    : IProjector,
      IProjectorHandler<ClientServiceCreated>, IProjectorHandler<ClientServiceRevised>,
      IProjectorHandler<ClientServiceRetired>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<ClientServiceCreated> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ClientServiceRevised> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ClientServiceRetired> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
