using Cntryl.Portia;
namespace Badger.Features.AccessControl.Events;

[Discriminator("bdgrz.rbac.role-permission.removed", 1)]
public sealed record RolePermissionRemoved(Uuid TenantId, Uuid RoleId, string Permission,
    Uuid CommandId, ulong ExpectedRevision, ActorAttribution Actor, Uuid AssignmentId) : DomainEvent;
