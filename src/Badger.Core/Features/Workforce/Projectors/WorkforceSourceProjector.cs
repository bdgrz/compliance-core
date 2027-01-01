using Cntryl.Portia;
using Badger.Features.Workforce.Events;
using Badger.Features.Workforce.Projections;
namespace Badger.Features.Workforce.Projectors;

public sealed partial class WorkforceSourceProjector(IWorkforceSourceProjection projection)
    : IProjector,
      IProjectorHandler<WorkforceSourceObserved>, IProjectorHandler<WorkforceSourceReconciled>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<WorkforceSourceObserved> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<WorkforceSourceReconciled> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
