using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Operations.Contracts;
using Badger.Features.Remediation.Models;
namespace Badger.Features.Remediation.Commands;

/// <summary>Cancels open corrective work with a reason; the expected revision belongs to the action.</summary>
[Discriminator("bdgrz.finding.corrective_action.cancel", 1)]
public sealed record CancelCorrectiveAction(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid FindingId,
    long ExpectedRevision, Uuid ActionId, string Reason)
    : IRequest<FindingView>, IControlOperationRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
