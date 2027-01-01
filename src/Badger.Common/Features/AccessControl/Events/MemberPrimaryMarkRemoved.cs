using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Events;

[Discriminator("bdgrz.rbac.member-primary-mark-removed", 1)]
public sealed record MemberPrimaryMarkRemoved(Uuid TenantId, Uuid MemberId, Uuid UserId, Uuid MembershipEpisodeId, Uuid DesignationId) : DomainEvent;
