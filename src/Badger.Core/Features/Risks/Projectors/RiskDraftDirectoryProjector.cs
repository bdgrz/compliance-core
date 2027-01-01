using Cntryl.Portia;
using Badger.Features.Risks.Readers;
using Badger.Features.Risks.Events;
using Badger.Features.Risks.Projections;
namespace Badger.Features.Risks.Projectors;

public sealed partial class RiskDraftDirectoryProjector(IRiskDraftDirectoryProjection projection)
    : IProjector,
      IProjectorHandler<RiskDraftCreated>, IProjectorHandler<RiskDraftRevised>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<RiskDraftCreated> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<RiskDraftRevised> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
