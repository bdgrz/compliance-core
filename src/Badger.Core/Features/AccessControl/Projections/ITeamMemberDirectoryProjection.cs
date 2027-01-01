using Cntryl.Portia;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
namespace Badger.Features.AccessControl.Projections;

/// <summary>Materializes team-member events into the queryable team-member directory.</summary>
public interface ITeamMemberDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
