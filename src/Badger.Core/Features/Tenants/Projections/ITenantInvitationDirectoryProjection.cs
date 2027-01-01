using Cntryl.Portia;
namespace Badger.Features.Tenants.Projections;

public interface ITenantInvitationDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default);
}
