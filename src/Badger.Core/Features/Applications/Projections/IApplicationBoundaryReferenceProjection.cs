using Cntryl.Portia;
namespace Badger.Features.Applications.Projections;

public interface IApplicationBoundaryReferenceProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
