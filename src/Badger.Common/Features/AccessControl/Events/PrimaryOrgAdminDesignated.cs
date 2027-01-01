using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Events;

[Discriminator("bdgrz.rbac.primary-org-admin-designated", 1)]
public sealed record PrimaryOrgAdminDesignated(Uuid TenantId, Uuid UserId, Uuid MembershipEpisodeId, Uuid DesignationId) : DomainEvent;
