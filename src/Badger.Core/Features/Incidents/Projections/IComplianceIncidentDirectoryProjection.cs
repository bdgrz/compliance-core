using Cntryl.Portia;
namespace Badger.Features.Incidents.Projections;

public interface IComplianceIncidentDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
