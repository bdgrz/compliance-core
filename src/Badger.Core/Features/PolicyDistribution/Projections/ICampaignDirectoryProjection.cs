using Cntryl.Portia;
namespace Badger.Features.PolicyDistribution.Projections;

public interface ICampaignDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
