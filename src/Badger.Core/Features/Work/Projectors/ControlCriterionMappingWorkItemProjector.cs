using Cntryl.Portia;
using Badger.Features.Work.Readers;
using Badger.Features.ControlMappings.Events;
using Badger.Features.Work.Projections;
namespace Badger.Features.Work.Projectors;

public sealed partial class ControlCriterionMappingWorkItemProjector(
    IControlCriterionMappingWorkItemProjection projection)
    : IProjector,
      IProjectorHandler<ControlCriterionMappingProposed>,
      IProjectorHandler<ControlCriterionMappingReviewed>,
      IProjectorHandler<ControlCriterionMappingRetired>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<ControlCriterionMappingProposed> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ControlCriterionMappingReviewed> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ControlCriterionMappingRetired> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
