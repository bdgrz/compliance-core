using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Boundaries.Contracts;
using Badger.Features.Boundaries.Models;
using Badger.Features.Programs.Contracts;

namespace Badger.Features.Boundaries.Commands;

[Discriminator("bdgrz.boundary.draft", 1)]
public sealed record DraftBoundary(Uuid CommandId, Uuid TenantId, Uuid ProgramId, long ExpectedRevision, BoundaryContent Content)
    : IRequest<BoundaryRegistration>, IBoundaryAuthoringRequest, IProgramScopedRequest, IClientManagementMutationRequest,
        IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
