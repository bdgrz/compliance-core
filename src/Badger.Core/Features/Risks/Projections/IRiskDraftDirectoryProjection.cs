using Cntryl.Portia;
namespace Badger.Features.Risks.Projections;

public interface IRiskDraftDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
