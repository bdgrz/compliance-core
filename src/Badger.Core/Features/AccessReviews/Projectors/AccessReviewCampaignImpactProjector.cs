using Cntryl.Portia;
using Badger.Features.AccessReviews.Services;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Events;
using Badger.Features.AccessReviews.Projections;
namespace Badger.Features.AccessReviews.Projectors;

public sealed partial class AccessReviewCampaignImpactProjector(
    IAccessReviewCampaignImpactProjection projection)
    : IProjector,
        IProjectorHandler<AccessReviewCampaignLaunched>,
        IProjectorHandler<AccessReviewCampaignCompleted>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<AccessReviewCampaignLaunched> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<AccessReviewCampaignCompleted> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
