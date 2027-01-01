using Cntryl.Portia;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
namespace Badger.Features.AccessControl.Projections;

/// <summary>Materializes role-directory events into the queryable role directory.</summary>
public interface IRoleDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
