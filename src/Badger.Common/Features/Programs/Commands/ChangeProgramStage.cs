using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Models;

namespace Badger.Features.Programs.Commands;

[Discriminator("bdgrz.program.stage.change", 1)]
public sealed record ChangeProgramStage(Uuid CommandId, Uuid TenantId, Uuid ProgramId, long ExpectedRevision,
    string Stage, NativeFactReference SupportingReference, ulong SupportingPosition, string Rationale)
    : IRequest, IProgramLeadMutationRequest, IClientManagementMutationRequest, ICallable, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
