using Cntryl.Portia;
using Badger.Features.Programs.Events;
using Badger.Features.Programs.Projections;
using Badger.Features.Readiness.Events;
namespace Badger.Features.Programs.Projectors;

public sealed partial class ProgramDirectoryProjector(IProgramDirectoryProjection projection)
    : IProjector,
      IProjectorHandler<ProgramCreated>, IProjectorHandler<ProgramRevised>,
      IProjectorHandler<ProgramCriteriaEditionSelected>,
      IProjectorHandler<TypeIEntryDecisionRecorded>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<ProgramCreated> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ProgramRevised> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ProgramCriteriaEditionSelected> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<TypeIEntryDecisionRecorded> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
