using Cntryl.Portia;

namespace Badger.Features.Tenants.Projections;

public interface IPlatformOperatorDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
