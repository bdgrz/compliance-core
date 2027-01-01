using Cntryl.Portia;
using Badger.Features.Examinations.Readers;
using Badger.Features.Examinations.Events;
using Badger.Features.Examinations.Projections;
namespace Badger.Features.Examinations.Projectors;

public sealed partial class ExaminationEngagementDirectoryProjector(
    IExaminationEngagementDirectoryProjection projection)
    : IProjector,
      IProjectorHandler<ExaminationEngagementOpened>,
      IProjectorHandler<ExaminationEngagementRevised>,
      IProjectorHandler<TypeIBaselineFrozen>,
      IProjectorHandler<TypeIBaselineAmended>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<ExaminationEngagementOpened> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ExaminationEngagementRevised> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<TypeIBaselineFrozen> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<TypeIBaselineAmended> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
