using Cntryl.Portia;
using Badger.Features.Work.Readers;
using Badger.Features.Evaluations.Events;
using Badger.Features.Work.Projections;
namespace Badger.Features.Work.Projectors;

public sealed partial class ControlEvaluationWorkItemProjector(
    IControlEvaluationWorkItemProjection projection)
    : IProjector,
      IProjectorHandler<ControlEvaluationStarted>,
      IProjectorHandler<ControlEvaluationStepRecorded>,
      IProjectorHandler<ControlEvaluationDeviationDisposed>,
      IProjectorHandler<ControlEvaluationSubmitted>,
      IProjectorHandler<ControlEvaluationReviewed>,
      IProjectorHandler<ControlEvaluationCancelled>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<ControlEvaluationStarted> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ControlEvaluationStepRecorded> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ControlEvaluationDeviationDisposed> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ControlEvaluationSubmitted> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ControlEvaluationReviewed> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ControlEvaluationCancelled> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
