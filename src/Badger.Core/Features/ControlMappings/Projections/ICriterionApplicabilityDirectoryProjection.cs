using Cntryl.Portia;
namespace Badger.Features.ControlMappings.Projections;

public interface ICriterionApplicabilityDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
