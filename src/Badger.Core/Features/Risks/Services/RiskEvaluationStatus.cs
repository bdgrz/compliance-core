using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Models;
namespace Badger.Features.Risks.Services;

/// <summary>Evaluates time-dependent status: acceptance expiry and annual reassessment.</summary>
public static class RiskEvaluationStatus
{
    public static RiskEvaluationView AsOf(RiskEvaluationView view, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(view);
        var acceptances = view.Acceptances
            .Select(acceptance => acceptance with
            {
                Status = now >= acceptance.ExpiresAt ? "expired" : "active",
            })
            .ToList();
        if (view.Assessments.Count == 0)
            return view with { Status = "unassessed", Acceptances = acceptances, ReassessmentDueAt = null };
        var residual = view.Assessments.Where(assessment => assessment.Phase == RiskEvaluation.Residual)
            .MaxBy(static assessment => assessment.AssessedAt);
        var due = residual?.AssessedAt.AddYears(1);
        var acceptance = residual is null
            ? null
            : acceptances.LastOrDefault(item => item.ResidualAssessmentId == residual.AssessmentId);
        var triggered = view.OpenReassessmentTriggers is { Count: > 0 };
        var status = (residual is null || now >= due || triggered, view.Treatment, residual, acceptance) switch
        {
            (true, _, _, _) => "reassessment_due",
            (_, null, _, _) => "assessed",
            (_, _, null, _) => "treatment_chosen",
            (_, { Kind: "accept" }, _, { Status: "active" }) => "accepted",
            (_, { Kind: "accept" }, _, { Status: "expired" }) => "reassessment_due",
            (_, { Kind: "accept" }, _, null) => "acceptance_pending",
            _ => "residual_assessed",
        };
        return view with { Status = status, Acceptances = acceptances, ReassessmentDueAt = due };
    }
}
