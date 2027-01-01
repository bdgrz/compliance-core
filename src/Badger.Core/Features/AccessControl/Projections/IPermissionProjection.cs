using Cntryl.Portia;
namespace Badger.Features.AccessControl.Projections;

public interface IPermissionProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
