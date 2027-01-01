using Cntryl.Portia;
using Badger.Features.ControlMappings.Events;
using Badger.Features.ControlMappings.Projections;
namespace Badger.Features.ControlMappings.Projectors;

public sealed partial class CriterionApplicabilityDirectoryV1Projector(
    ICriterionApplicabilityDirectoryProjection projection)
    : IProjector,
      IProjectorHandler<CriterionNotApplicableProposed>,
      IProjectorHandler<CriterionApplicabilityReviewed>,
      IProjectorHandler<CriterionNotApplicableWithdrawn>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<CriterionNotApplicableProposed> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<CriterionApplicabilityReviewed> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<CriterionNotApplicableWithdrawn> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
