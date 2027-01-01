using Cntryl.Portia;
namespace Badger.Features.AccessControl.Projections;

interface IActualStaffEngagementLocatorProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEventRecord source, IProjectorContext context, CancellationToken ct);
}
