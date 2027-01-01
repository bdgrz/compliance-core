using Cntryl.Portia;
namespace Badger.Features.Workforce.Projections;

public interface IWorkforceSourceProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
