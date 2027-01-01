using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Operations.Contracts;
using Badger.Features.Remediation.Models;
namespace Badger.Features.Remediation.Commands;

/// <summary>Changes an open action's description, owner and due date at the action's expected revision.</summary>
[Discriminator("bdgrz.finding.corrective_action.change", 1)]
public sealed record ChangeCorrectiveAction(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid FindingId,
    Uuid ActionId, long ExpectedRevision, string Description, Uuid OwnerMemberId, DateOnly DueOn)
    : IRequest<FindingView>, IControlOperationRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
