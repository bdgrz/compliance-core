using Cntryl.Portia;
namespace Badger.Features.Work.Projections;

public interface ICorrectiveActionWorkItemProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
