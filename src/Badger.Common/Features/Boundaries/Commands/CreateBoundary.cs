using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Boundaries.Contracts;
using Badger.Features.Boundaries.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Boundaries.Commands;

/// <summary>Starts the one boundary of a program. The program identifies both the boundary and this operation.</summary>
[Discriminator("bdgrz.boundary.create", 1)]
public sealed record CreateBoundary(Uuid TenantId, Uuid ProgramId, BoundaryContent Content)
    : IRequest<BoundaryRegistration>, IBoundaryAuthoringRequest, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => ProgramId;
}
