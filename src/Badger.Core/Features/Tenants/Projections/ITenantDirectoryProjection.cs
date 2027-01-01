using Cntryl.Portia;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
namespace Badger.Features.Tenants.Projections;

/// <summary>Materializes tenant-registration events into the queryable tenant directory.</summary>
public interface ITenantDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
