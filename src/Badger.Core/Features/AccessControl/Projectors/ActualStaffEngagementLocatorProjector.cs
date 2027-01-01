using Cntryl.Portia;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Projections;
namespace Badger.Features.AccessControl.Projectors;

sealed partial class ActualStaffEngagementLocatorProjector(IActualStaffEngagementLocatorProjection projection)
    : IProjector, IProjectorHandler<ServiceEngagementAcceptanceRecorded>, IProjectorHandler<ServiceEngagementStaffAssigned>
{
    public const string WorkloadName = "ActualStaffEngagementLocatorV1";

    public async ValueTask<Result> HandleAsync(IProjectorContext<ServiceEngagementAcceptanceRecorded> context,
        CancellationToken ct)
    {
        await projection.ApplyAsync(context.Source, context, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ServiceEngagementStaffAssigned> context,
        CancellationToken ct)
    {
        await projection.ApplyAsync(context.Source, context, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
