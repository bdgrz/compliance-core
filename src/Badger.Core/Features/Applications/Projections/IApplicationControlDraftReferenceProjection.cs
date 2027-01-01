using Cntryl.Portia;
namespace Badger.Features.Applications.Projections;

public interface IApplicationControlDraftReferenceProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
