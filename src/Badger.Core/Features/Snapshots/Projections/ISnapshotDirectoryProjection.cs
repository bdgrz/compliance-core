using Cntryl.Portia;
namespace Badger.Features.Snapshots.Projections;

public interface ISnapshotDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
