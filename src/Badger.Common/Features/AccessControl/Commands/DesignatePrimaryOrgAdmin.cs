using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
namespace Badger.Features.AccessControl.Commands;

[Discriminator("bdgrz.rbac.designate-primary-org-admin", 1)]
public sealed record DesignatePrimaryOrgAdmin(Uuid CommandId, Uuid TenantId, Uuid UserId, Uuid MembershipEpisodeId) : IRequest, IClientRbacMutationRequest, ICallable, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
