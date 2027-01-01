using Cntryl.Portia;
namespace Badger.Features.Workforce.Projections;

public interface IServiceIdentityDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
