using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Risks.Models;

public sealed record RiskEvaluationView(Uuid TenantId, Uuid ProgramId, Uuid RiskId,
    long Revision, string Status, IReadOnlyList<RiskAssessmentView> Assessments,
    RiskTreatmentView? Treatment, IReadOnlyList<RiskAcceptanceView> Acceptances,
    DateTimeOffset? ReassessmentDueAt, ActorReference? LastChangedBy,
    DateTimeOffset? LastChangedAt)
{
    /// <summary>Open M0-D10 reassessment triggers, evaluated when read; never projected.</summary>
    public IReadOnlyList<RiskReassessmentTriggerView>? OpenReassessmentTriggers { get; init; }

    /// <summary>The latest requested residual assessment or acceptance, read from its source; never projected.</summary>
    public RiskDecisionStatusView? LatestDecision { get; init; }
}
