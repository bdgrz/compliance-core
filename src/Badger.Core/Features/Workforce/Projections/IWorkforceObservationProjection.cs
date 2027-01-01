using Cntryl.Portia;
namespace Badger.Features.Workforce.Projections;

public interface IWorkforceObservationProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
