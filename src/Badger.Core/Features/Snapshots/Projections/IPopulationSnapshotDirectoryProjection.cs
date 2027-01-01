using Cntryl.Portia;
namespace Badger.Features.Snapshots.Projections;

public interface IPopulationSnapshotDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
