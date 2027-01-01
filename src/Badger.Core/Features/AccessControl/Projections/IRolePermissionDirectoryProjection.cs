using Cntryl.Portia;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
namespace Badger.Features.AccessControl.Projections;

/// <summary>Materializes role-permission events into the queryable role-permission directory.</summary>
public interface IRolePermissionDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
