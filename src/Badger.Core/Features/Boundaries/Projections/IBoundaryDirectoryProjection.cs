using Cntryl.Portia;
namespace Badger.Features.Boundaries.Projections;

public interface IBoundaryDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
