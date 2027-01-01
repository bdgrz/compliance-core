using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Boundaries.Contracts;
namespace Badger.Features.Boundaries.Commands;

[Discriminator("bdgrz.boundary.review", 1)]
public sealed record ReviewBoundary(Uuid CommandId, Uuid TenantId, Uuid BoundaryId, Uuid DraftVersionId,
    long ExpectedRevision, string Outcome, string Rationale, Uuid? SeparationOfDutiesWaiverId = null)
    : IRequest, IBoundaryAuthoringRequest, IBoundaryProgramResourceRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
