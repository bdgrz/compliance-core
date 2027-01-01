using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Evidence.Commands;

/// <summary>Cancels an open request with a rationale. <paramref name="ExpectedRevision" /> is the request's revision.</summary>
[Discriminator("bdgrz.evidence.request.cancel", 2)]
public sealed record CancelEvidenceRequest(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid EvidenceRequestId,
    long ExpectedRevision, string Rationale)
    : IRequest<EvidenceRequestView>, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest,
        ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
