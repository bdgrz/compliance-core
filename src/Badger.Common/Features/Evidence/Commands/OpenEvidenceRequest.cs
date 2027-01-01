using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Evidence.Commands;

/// <summary>
///     Asks a member for one piece of evidence by a due date, optionally for one control. The caller chooses
///     <paramref name="EvidenceRequestId" />; it is the request identity and the logical operation, so an exact retry
///     returns the original request and a different intent under the same id conflicts.
/// </summary>
[Discriminator("bdgrz.evidence.request.open", 2)]
public sealed record OpenEvidenceRequest(Uuid EvidenceRequestId, Uuid TenantId, Uuid ProgramId, string Title,
    string Instructions, Uuid OwnerMemberId, DateOnly DueOn, Uuid? ControlId = null)
    : IRequest<EvidenceRequestView>, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest,
        ICallable
{
    Uuid IIdentifiedRequest.RequestId => EvidenceRequestId;
}
