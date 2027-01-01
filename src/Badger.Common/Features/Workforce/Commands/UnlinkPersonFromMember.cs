using Badger.Features.AccessControl.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Workforce.Contracts;
using Cntryl.Portia;

namespace Badger.Features.Workforce.Commands;

[Discriminator("bdgrz.workforce.person.member.unlink", 1)]
public sealed record UnlinkPersonFromMember(Uuid CommandId, Uuid TenantId, Uuid PersonId, Uuid UserId)
    : IRequest<UnitResult>, IIdentifiedRequest, IWorkforceRequest, IClientManagementMutationRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
