using Cntryl.Portia;
using Badger.Features.Work.Readers;
using Badger.Features.Evidence.Events;
using Badger.Features.Work.Projections;
namespace Badger.Features.Work.Projectors;

public sealed partial class EvidenceWorkItemProjector(IEvidenceWorkItemProjection projection)
    : IProjector,
      IProjectorHandler<EvidenceRequestOpened>, IProjectorHandler<EvidenceRequestFulfilled>,
      IProjectorHandler<EvidenceRequestCancelled>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<EvidenceRequestOpened> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<EvidenceRequestFulfilled> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<EvidenceRequestCancelled> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
