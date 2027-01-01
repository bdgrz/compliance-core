using Cntryl.Portia;
using Badger.Features.PolicyDistribution.Readers;
using Badger.Features.PolicyDistribution.Events;
using Badger.Features.PolicyDistribution.Projections;
namespace Badger.Features.PolicyDistribution.Projectors;

public sealed partial class CampaignDirectoryProjector(ICampaignDirectoryProjection projection)
    : IProjector,
      IProjectorHandler<PolicyCampaignLaunched>, IProjectorHandler<PolicyCampaignClosed>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<PolicyCampaignLaunched> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<PolicyCampaignClosed> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
