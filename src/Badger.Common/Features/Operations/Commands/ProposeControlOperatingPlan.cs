using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Operations.Commands;

/// <summary>
///     Proposes owner, backup owner, reviewer, cadence, and effective date for the control's exact
///     current approved version. <paramref name="PlanVersionId" /> is the immutable plan version and the logical
///     operation identity, so an exact retry returns the original view; <paramref name="ExpectedRevision" /> is the
///     plan line's logical revision. The plan takes effect only after an independent approval. While another plan
///     is pending, <paramref name="ReplacesPlanVersionId" /> must name it; the replaced plan can then never be
///     approved, so a pending plan whose control version moved on does not hold the line.
/// </summary>
[Discriminator("bdgrz.control.operating_plan.propose", 2)]
public sealed record ProposeControlOperatingPlan(Uuid PlanVersionId, Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    long ExpectedRevision, Uuid ControlVersionId, OperatingHolder Owner, OperatingHolder? BackupOwner,
    Uuid ReviewerMemberId, ControlCadence Cadence, DateOnly EffectiveFrom, string Rationale,
    Uuid? SeparationOfDutiesWaiverId = null, Uuid? ReplacesPlanVersionId = null)
    : IRequest<ControlOperatingPlanView>, IProgramScopedRequest, IClientManagementMutationRequest,
        IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => PlanVersionId;
}
