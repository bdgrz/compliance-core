using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Contracts;
using Badger.Features.Readiness.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.Operations.Commands;

/// <summary>
///     The approver's personal decision to put a pending operating plan into effect; HTTP-only.
///     <paramref name="CommandId" /> is the logical operation identity. The proposer cannot approve without an
///     approved waiver.
/// </summary>
[Discriminator("bdgrz.control.operating_plan.approve", 2)]
public sealed record ApproveControlOperatingPlan(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    long ExpectedRevision, Uuid PlanVersionId, string Rationale, Uuid? SeparationOfDutiesWaiverId = null)
    : IRequest<ControlOperatingPlanView>, IProgramScopedRequest, IClientManagementMutationRequest,
        IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
