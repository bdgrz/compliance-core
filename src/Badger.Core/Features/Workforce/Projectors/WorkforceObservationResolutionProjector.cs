using Cntryl.Portia;
using Badger.Features.Workforce.Events;
using Badger.Features.Workforce.Projections;
namespace Badger.Features.Workforce.Projectors;

public sealed partial class WorkforceObservationResolutionProjector(
    IWorkforceObservationResolutionProjection projection)
    : IProjector,
      IProjectorHandler<WorkforceObservationResolved>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<WorkforceObservationResolved> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
