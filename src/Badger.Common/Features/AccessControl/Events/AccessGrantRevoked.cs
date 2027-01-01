using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Events;

[Discriminator("bdgrz.access-grant.revoked", 1)]
public sealed record AccessGrantRevoked(
    Uuid TenantId,
    Uuid GrantId,
    ActorReference RevokedBy,
    DateTimeOffset RevokedAt) : DomainEvent;
