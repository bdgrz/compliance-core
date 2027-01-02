using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Evaluations.Models;

/// <summary>
///     A control design and implementation evaluation against one exact control version. State is
///     in_progress, submitted, accepted, or cancelled. Retest status is not_required, required, in_progress,
///     passed, or failed. Every submission and review stays in history.
/// </summary>
public sealed record ControlEvaluationView(Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    Uuid EvaluationId, long Revision, Uuid ControlVersionId, string State, int Round,
    Uuid EvaluatorMemberId, ActorReference StartedBy, DateTimeOffset StartedAt,
    IReadOnlyList<ControlEvaluationStepView> Steps,
    IReadOnlyList<EvaluationDeviationView> Deviations,
    IReadOnlyList<EvaluationSubmissionView> Submissions,
    IReadOnlyList<ControlEvaluationReviewView> Reviews, ControlEvaluationReviewView? LatestReview,
    string? AcceptedOverall, Uuid? RetestOfEvaluationId, IReadOnlyList<Uuid> RetestOfDeviationIds,
    string RetestStatus, IReadOnlyList<Uuid> RetestEvaluationIds)
{
    public Uuid? PlanVersionId { get; init; }
    public long? PlanVersion { get; init; }

    /// <summary>Why the evaluation was ended without an accepted review.</summary>
    public string? CancellationRationale { get; init; }

    /// <summary>The only evaluation id a new retest of this evaluation can use, or null while none can start.</summary>
    public Uuid? NextRetestEvaluationId { get; init; }
}
