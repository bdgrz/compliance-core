using Cntryl.Portia;
namespace Badger.Features.Changes.Projections;

public interface ISignificantChangeDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
