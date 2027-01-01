using Cntryl.Portia;
namespace Badger.Features.Tenants.Events;

[Discriminator("bdgrz.tenant.activated", 1)]
public sealed record TenantActivated(Uuid TenantId, Uuid FirstAdministratorUserId) : DomainEvent;
