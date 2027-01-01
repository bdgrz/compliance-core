using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Models;

namespace Badger.Features.Programs.Commands;

[Discriminator("bdgrz.program.create", 3)]
public sealed record CreateProgramV3(Uuid ProgramId, Uuid TenantId, string Name, ProgramPlan Plan, Uuid EditionId)
    : IRequest<ProgramRegistration>, IProgramManagementRequest, IClientManagementMutationRequest, ICallable, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => ProgramId;
}
