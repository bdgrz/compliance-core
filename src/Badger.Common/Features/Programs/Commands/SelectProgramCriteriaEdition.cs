using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Programs.Commands;

[Discriminator("bdgrz.program.criteria.select", 1)]
public sealed record SelectProgramCriteriaEdition(Uuid CommandId, Uuid TenantId, Uuid ProgramId,
    long ExpectedRevision, Uuid EditionId) : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, ICallable, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
