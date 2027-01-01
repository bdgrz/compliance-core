using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Evaluations.Models;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.Evaluations.Services;

/// <summary>Resolves the deviation routing of an evaluation read.</summary>
static class ControlEvaluationSource
{
    public static RequestError EvaluationNotFound() =>
        new(RequestErrorKind.NotFound, "The control evaluation was not found.");

    /// <summary>Marks submitted material deviations whose finding now exists as routed.</summary>
    public static ControlEvaluationView WithRouting(ControlEvaluationView view,
        FindingReadSnapshot remediation)
    {
        static EvaluationDeviationView Route(EvaluationDeviationView deviation,
            FindingReadSnapshot remediation) =>
            deviation.FindingId is { } findingId && remediation.Contains(findingId)
                ? deviation with { Status = ControlEvaluationStates.RoutedToFinding }
                : deviation;

        return view with
        {
            Deviations = view.Deviations.Select(d => Route(d, remediation)).ToArray(),
            Submissions = view.Submissions.Select(submission => submission with
            {
                Deviations = submission.Deviations.Select(d => Route(d, remediation)).ToArray(),
            }).ToArray(),
        };
    }
}
