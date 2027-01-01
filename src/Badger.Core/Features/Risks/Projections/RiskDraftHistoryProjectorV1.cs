using Cntryl.Portia;
using Badger.Features.Risks.History;
using Badger.Features.Risks.Events;
namespace Badger.Features.Risks.Projections;

public sealed partial class RiskDraftHistoryProjectorV1(
    IRiskDraftHistoryDirectoryProjection projection)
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
