using Cntryl.Portia;
namespace Badger.Features.Applications.Projections;

public interface IAccessReviewScopeDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
