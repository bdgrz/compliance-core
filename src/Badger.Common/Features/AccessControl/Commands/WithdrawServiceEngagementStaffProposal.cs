using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Commands;

/// <summary>Withdraws the current tentative proposal of one staff member from the open draft of a service engagement.</summary>
[Discriminator("bdgrz.service-engagement.staff.withdraw", 1)]
public sealed record WithdrawServiceEngagementStaffProposal(Uuid CommandId, Uuid TenantId, Uuid EngagementId,
    Uuid StaffMemberId, long ExpectedRevision, string Reason)
    : IRequest<ServiceEngagementView>, IIndependenceAdministrationRequest, IClientManagementMutationRequest,
        IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
