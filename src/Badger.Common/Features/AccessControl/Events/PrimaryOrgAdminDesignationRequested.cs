using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Events;

[Discriminator("bdgrz.rbac.primary-org-admin-designation-requested", 1)]
public sealed record PrimaryOrgAdminDesignationRequested(Uuid TenantId, Uuid UserId, Uuid MembershipEpisodeId, Uuid DesignationId, ActorAttribution RequestedBy) : DomainEvent;
