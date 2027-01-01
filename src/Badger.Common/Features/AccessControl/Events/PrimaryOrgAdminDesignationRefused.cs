using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Events;

[Discriminator("bdgrz.rbac.primary-org-admin-designation-refused", 1)]
public sealed record PrimaryOrgAdminDesignationRefused(Uuid TenantId, Uuid UserId, Uuid MembershipEpisodeId, Uuid DesignationId, string Reason) : DomainEvent;
