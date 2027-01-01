using Cntryl.Portia;
using Badger.Features.Work.Readers;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Events;
using Badger.Features.Work.Projections;
namespace Badger.Features.Work.Projectors;

public sealed partial class ControlOperatingPlanWorkItemProjector(
    IControlOperatingPlanWorkItemProjection projection)
    : IProjector,
      IProjectorHandler<ControlOperatingPlanProposed>,
      IProjectorHandler<ControlOperatingPlanApproved>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<ControlOperatingPlanProposed> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ControlOperatingPlanApproved> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
