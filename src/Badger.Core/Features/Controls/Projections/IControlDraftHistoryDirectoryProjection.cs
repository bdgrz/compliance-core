using Cntryl.Portia;
namespace Badger.Features.Controls.Projections;

public interface IControlDraftHistoryDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
