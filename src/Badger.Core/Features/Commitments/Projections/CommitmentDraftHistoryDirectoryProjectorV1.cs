using Cntryl.Portia;
using Badger.Features.Commitments.History;
using Badger.Features.Commitments.Events;
namespace Badger.Features.Commitments.Projections;

public sealed partial class CommitmentDraftHistoryDirectoryProjectorV1(
    ICommitmentDraftHistoryDirectoryProjection projection)
    : IProjector,
      IProjectorHandler<CommitmentDraftCreated>, IProjectorHandler<CommitmentDraftRevised>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<CommitmentDraftCreated> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<CommitmentDraftRevised> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
