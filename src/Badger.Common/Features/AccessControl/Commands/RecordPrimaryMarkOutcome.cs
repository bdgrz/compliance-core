using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
namespace Badger.Features.AccessControl.Commands;

[Discriminator("bdgrz.rbac.record-primary-mark-outcome", 1)]
public sealed record RecordPrimaryMarkOutcome(Uuid TenantId, Uuid UserId, Uuid MembershipEpisodeId, Uuid DesignationId) : IRequest, IRbacManagementRequest;
