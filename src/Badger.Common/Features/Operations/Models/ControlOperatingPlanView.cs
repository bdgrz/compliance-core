using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Operations.Models;

/// <summary>
///     One version of a control's operating plan: owner, backup owner, reviewer, cadence, and the
///     expected evidence copied from the exact approved control version. Status is
///     pending_approval, approved, superseded, or replaced. A replaced version was never approved: a later
///     proposal ended it while it was pending.
/// </summary>
public sealed record ControlOperatingPlanView(Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    Uuid PlanVersionId, long Revision, string Status, Uuid ControlVersionId,
    OperatingHolder Owner, OperatingHolder? BackupOwner, Uuid ReviewerMemberId,
    ControlCadence Cadence, string CadenceDescription, IReadOnlyList<string> ExpectedEvidence,
    DateOnly EffectiveFrom, DateOnly? EffectiveUntil, string Rationale, Uuid ProposerMemberId,
    ActorReference ProposedBy, DateTimeOffset ProposedAt,
    Uuid? ProposalSeparationOfDutiesWaiverId = null, ActorReference? ApprovedBy = null,
    DateTimeOffset? ApprovedAt = null, string? ApprovalRationale = null,
    Uuid? ApprovalSeparationOfDutiesWaiverId = null,
    IReadOnlyList<OccurrenceReassignmentView>? Reassignments = null);
