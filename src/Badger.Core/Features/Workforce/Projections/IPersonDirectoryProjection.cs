using Cntryl.Portia;
namespace Badger.Features.Workforce.Projections;

public interface IPersonDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
