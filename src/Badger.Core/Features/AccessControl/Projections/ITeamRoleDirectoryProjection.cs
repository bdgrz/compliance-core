using Cntryl.Portia;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
namespace Badger.Features.AccessControl.Projections;

/// <summary>Materializes team-role events into the queryable team-role directory.</summary>
public interface ITeamRoleDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
