using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Controls.Projections;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Projections;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Controls.Aggregates;
using Badger.Features.Evaluations.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Remediation.Models;
namespace Badger.Features.Controls.Services;

/// <summary>Resolves retained finding relationships through canonical IDs and the owning control identifier.</summary>
static class ControlImpactRelationships
{
    public static IReadOnlyList<FindingView> Findings(ControlReadSnapshot subject,
        ControlOperationsSnapshot operations, IReadOnlyList<ControlEvaluationView> evaluations,
        FindingReadSnapshot remediation)
    {
        var evaluationIds = evaluations.Select(static evaluation => evaluation.EvaluationId).ToHashSet();
        var deviationIds = evaluations.SelectMany(static evaluation => evaluation.Deviations)
            .Select(static deviation => deviation.DeviationId).ToHashSet();
        return [.. remediation.Findings.Where(finding =>
            finding.Links.Any(MatchesLink) ||
            finding.Source.RecordId is { } sourceId &&
            (finding.Source.Kind is "control_occurrence" or "occurrence_review" &&
             operations.OccurrenceControlId(sourceId) == subject.Id ||
             finding.Source.Kind == "evaluation_deviation" && deviationIds.Contains(sourceId)))];

        bool MatchesLink(FindingLink link)
        {
            if (link.Kind == "control" &&
                ControlDraft.IdFor(subject.TenantId, subject.ProgramId, link.Reference) == subject.Id)
                return true;
            if (!Uuid.TryParse(link.Reference, null, out var id))
                return false;
            return link.Kind switch
            {
                "control" => id == subject.Id,
                "control_occurrence" => operations.OccurrenceControlId(id) == subject.Id,
                "control_evaluation" => evaluationIds.Contains(id),
                _ => false,
            };
        }
    }
}
