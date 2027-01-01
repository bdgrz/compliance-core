using Cntryl.Portia;
namespace Badger.Features.AccessReviews.Projections;

public interface IAccessPopulationDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
