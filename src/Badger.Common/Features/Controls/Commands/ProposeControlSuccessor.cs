using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Controls.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Controls.Commands;

[Discriminator("bdgrz.control.successor.propose", 2)]
public sealed record ProposeControlSuccessor(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    Uuid ExpectedApprovedVersionId, ControlDraftContent Content)
    : IRequest<ControlSuccessorRegistration>, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
