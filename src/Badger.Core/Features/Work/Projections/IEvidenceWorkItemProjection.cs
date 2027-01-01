using Cntryl.Portia;
namespace Badger.Features.Work.Projections;

public interface IEvidenceWorkItemProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
