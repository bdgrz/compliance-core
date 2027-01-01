using Cntryl.Portia;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.AccessControl.Aggregates;
namespace Badger.Features.Tenants.Projections;

/// <summary>Materializes membership events into the queryable tenant-membership directory.</summary>
public interface ITenantMembershipDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
