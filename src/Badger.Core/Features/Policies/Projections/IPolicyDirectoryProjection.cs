using Cntryl.Portia;
namespace Badger.Features.Policies.Projections;

public interface IPolicyDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
