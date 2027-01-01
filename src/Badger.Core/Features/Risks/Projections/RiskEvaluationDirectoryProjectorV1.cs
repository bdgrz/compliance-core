using Cntryl.Portia;
using Badger.Features.Risks.Readers;
using Badger.Features.Risks.Events;
namespace Badger.Features.Risks.Projections;

public sealed partial class RiskEvaluationDirectoryProjectorV1(
    IRiskEvaluationDirectoryProjection projection)
    : IProjector,
      IProjectorHandler<RiskAssessmentRecorded>, IProjectorHandler<RiskTreatmentChosen>,
      IProjectorHandler<RiskAccepted>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<RiskAssessmentRecorded> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<RiskTreatmentChosen> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<RiskAccepted> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
