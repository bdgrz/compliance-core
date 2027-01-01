using Cntryl.Portia;
namespace Badger.Features.Programs.Projections;

public interface IClientServiceDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
