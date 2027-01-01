using Cntryl.Portia;
namespace Badger.Features.Risks.Projections;

public interface IRiskDraftHistoryDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
