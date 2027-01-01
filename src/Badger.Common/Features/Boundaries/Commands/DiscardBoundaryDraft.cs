using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Boundaries.Contracts;
namespace Badger.Features.Boundaries.Commands;

[Discriminator("bdgrz.boundary.draft.discard", 1)]
public sealed record DiscardBoundaryDraft(Uuid CommandId, Uuid TenantId, Uuid BoundaryId,
    Uuid DraftVersionId, long ExpectedRevision, string Rationale)
    : IRequest, IBoundaryAuthoringRequest, IBoundaryProgramResourceRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
