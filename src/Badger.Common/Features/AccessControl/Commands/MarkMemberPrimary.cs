using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
namespace Badger.Features.AccessControl.Commands;

[Discriminator("bdgrz.rbac.mark-member-primary", 1)]
public sealed record MarkMemberPrimary(Uuid TenantId, Uuid UserId, Uuid MembershipEpisodeId, Uuid DesignationId) : IRequest, IRbacManagementRequest;
