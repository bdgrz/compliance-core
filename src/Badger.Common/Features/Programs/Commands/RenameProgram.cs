using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Models;

namespace Badger.Features.Programs.Commands;

[Discriminator("bdgrz.program.rename", 1)]
public sealed record RenameProgram(Uuid CommandId, Uuid TenantId, Uuid ProgramId, long ExpectedRevision, string Name)
    : IRequest, IProgramLeadMutationRequest, IClientManagementMutationRequest, ICallable, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
