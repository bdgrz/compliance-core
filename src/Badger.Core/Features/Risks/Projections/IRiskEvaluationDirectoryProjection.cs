using Cntryl.Portia;
namespace Badger.Features.Risks.Projections;

public interface IRiskEvaluationDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
