using Cntryl.Portia;
namespace Badger.Features.TechnologyInventory.Projections;

public interface ITechnologyInventoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
