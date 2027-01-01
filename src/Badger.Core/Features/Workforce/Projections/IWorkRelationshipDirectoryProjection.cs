using Cntryl.Portia;
namespace Badger.Features.Workforce.Projections;

public interface IWorkRelationshipDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
