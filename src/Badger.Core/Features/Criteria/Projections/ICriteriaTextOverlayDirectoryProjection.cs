using Cntryl.Portia;
namespace Badger.Features.Criteria.Projections;

public interface ICriteriaTextOverlayDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
