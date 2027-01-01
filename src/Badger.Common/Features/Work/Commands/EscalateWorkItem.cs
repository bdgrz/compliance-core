using Cntryl.Portia;
using Badger.Features.Work.Contracts;
using Badger.Features.Operations.Contracts;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Work.Models;
namespace Badger.Features.Work.Commands;

/// <summary>The current assignee raises work to program managers for visibility; it does not reassign.</summary>
[Discriminator("bdgrz.work.escalate", 2)]
public sealed record EscalateWorkItem(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid WorkItemId, long ExpectedRevision,
    string Reason)
    : IRequest<WorkItemDetailView>, IControlOperationRequest, ICallable, IIdentifiedRequest, IWorkAssignmentCommand
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
