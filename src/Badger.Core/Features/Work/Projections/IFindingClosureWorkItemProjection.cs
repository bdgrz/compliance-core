using Cntryl.Portia;
namespace Badger.Features.Work.Projections;

public interface IFindingClosureWorkItemProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
