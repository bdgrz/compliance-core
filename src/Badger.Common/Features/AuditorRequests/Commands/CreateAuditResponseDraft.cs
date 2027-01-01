using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AuditorRequests.Commands;

/// <summary>
///     Admits one response draft on the open request. <paramref name="ResponseId" /> is the logical operation and the
///     response identity; <paramref name="ExpectedRequestRevision" /> is the revision of the request, never of the new
///     response. The complete draft is frozen on the request before the 202 acknowledgment and the response owner is
///     materialized independently.
/// </summary>
[Discriminator("bdgrz.auditor-requests.create-audit-response-draft", 2)]
public sealed record CreateAuditResponseDraft(Uuid TenantId, Uuid ProgramId, Uuid RequestId, Uuid ResponseId,
    string Summary, IReadOnlyList<Uuid> EvidenceArtifactIds, long ExpectedRequestRevision)
    : IRequest<OperationAcceptedResponse>, IProgramScopedRequest, IClientManagementMutationRequest,
        IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => ResponseId;
}
