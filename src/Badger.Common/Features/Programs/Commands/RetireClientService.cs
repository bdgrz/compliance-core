using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Exports.Commands;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Programs.Commands;

[Discriminator("bdgrz.client-service.retire", 1)]
public sealed record RetireClientService(Uuid CommandId, Uuid TenantId, Uuid ServiceId, long ExpectedRevision,
    string Rationale) : IRequest, IClientServiceProgramResourceRequest, IClientManagementMutationRequest, ICallable, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
