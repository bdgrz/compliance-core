using Cntryl.Portia;
namespace Badger.Features.ControlMappings.Projections;

public interface IControlMappingDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
