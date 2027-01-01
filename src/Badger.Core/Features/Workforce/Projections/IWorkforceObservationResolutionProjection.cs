using Cntryl.Portia;
namespace Badger.Features.Workforce.Projections;

public interface IWorkforceObservationResolutionProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
