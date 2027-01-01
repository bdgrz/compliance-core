using Cntryl.Portia;
using Badger.Features.Changes.Aggregates;
using Badger.Features.Changes.Events;
using Badger.Features.Changes.Projections;
namespace Badger.Features.Changes.Projectors;

public sealed partial class SignificantChangeDirectoryProjector(
    ISignificantChangeDirectoryProjection projection)
    : IProjector,
      IProjectorHandler<SignificantChangeRecorded>,
      IProjectorHandler<SignificantChangeRevised>,
      IProjectorHandler<SignificantChangeImpactAssessed>,
      IProjectorHandler<ImpactReviewWorkLinked>,
      IProjectorHandler<SignificantChangeSystemDescriptionDecisionRecorded>
{
    public const string ProjectorName = "SignificantChangeDirectoryV2";

    public async ValueTask<Result> HandleAsync(IProjectorContext<SignificantChangeRecorded> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<SignificantChangeRevised> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<SignificantChangeImpactAssessed> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ImpactReviewWorkLinked> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<SignificantChangeSystemDescriptionDecisionRecorded> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
