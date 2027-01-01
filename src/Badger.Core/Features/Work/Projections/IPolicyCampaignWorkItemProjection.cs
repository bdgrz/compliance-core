using Cntryl.Portia;
namespace Badger.Features.Work.Projections;

public interface IPolicyCampaignWorkItemProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
