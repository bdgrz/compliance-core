using Cntryl.Portia;
namespace Badger.Features.Programs.Projections;

public interface IProgramDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
