using Cntryl.Portia;
namespace Badger.Features.Controls.Projections;

public interface IControlDraftDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
