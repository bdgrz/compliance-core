using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Boundaries.Contracts;
using Badger.Features.Programs.Contracts;

namespace Badger.Features.Boundaries.Commands;

[Discriminator("bdgrz.boundary.draft.review", 1)]
public sealed record ReviewBoundaryDraft(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid DraftVersionId,
    long ExpectedRevision, string Outcome, string Rationale, DateOnly? EffectiveFrom = null,
    Uuid? SeparationOfDutiesWaiverId = null, string? ImpactDigest = null)
    : IRequest, IBoundaryAuthoringRequest, IProgramScopedRequest, IProgramLeadMutationRequest,
        IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
