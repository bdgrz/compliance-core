using Cntryl.Portia;
namespace Badger.Features.PolicyDistribution.Projections;

public interface ITrainingRequirementDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
