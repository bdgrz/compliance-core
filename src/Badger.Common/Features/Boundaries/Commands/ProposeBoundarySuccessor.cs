using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Boundaries.Contracts;
using Badger.Features.Boundaries.Models;
namespace Badger.Features.Boundaries.Commands;

[Discriminator("bdgrz.boundary.successor.propose", 1)]
public sealed record ProposeBoundarySuccessor(Uuid CommandId, Uuid TenantId, Uuid BoundaryId,
    Uuid ExpectedApprovedVersionId, BoundaryContent Content, long ExpectedRevision)
    : IRequest<BoundaryRegistration>, IBoundaryAuthoringRequest, IBoundaryProgramResourceRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
