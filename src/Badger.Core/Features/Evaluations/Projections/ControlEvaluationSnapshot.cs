using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Evaluations.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Evaluations.Projections;

/// <summary>
///     Every evaluation of one program composed from their own streams, with the fence they were read at. Retest
///     relationships are composed here from the retests' own facts; no evaluation stream records them.
/// </summary>
public sealed class ControlEvaluationSnapshot(IReadOnlyList<ControlEvaluationView> evaluations, SourceFence fence)
{
    /// <summary>Every evaluation in the order of the streams' first facts.</summary>
    public IReadOnlyList<ControlEvaluationView> Evaluations { get; } = evaluations;

    /// <summary>The fence the snapshot was read at.</summary>
    public SourceFence Fence { get; } = fence;

    /// <summary>One evaluation of the control, or null.</summary>
    public ControlEvaluationView? Read(Uuid controlId, Uuid evaluationId) => Evaluations.FirstOrDefault(
        evaluation => evaluation.ControlId == controlId && evaluation.EvaluationId == evaluationId);

    /// <summary>One evaluation by its exact identity, or null.</summary>
    public ControlEvaluationView? Read(Uuid evaluationId) =>
        Evaluations.FirstOrDefault(evaluation => evaluation.EvaluationId == evaluationId);

    /// <summary>A control's evaluations, newest first.</summary>
    public IReadOnlyList<ControlEvaluationView> ReadControl(Uuid controlId) => Evaluations
        .Where(evaluation => evaluation.ControlId == controlId)
        .OrderByDescending(static evaluation => evaluation.StartedAt)
        .ThenBy(static evaluation => evaluation.EvaluationId.ToString(), StringComparer.Ordinal).ToArray();

    /// <summary>Current evaluation rounds awaiting independent review, oldest first.</summary>
    public IReadOnlyList<ControlEvaluationView> AwaitingReview() => Evaluations
        .Where(static evaluation => evaluation.State == ControlEvaluationStates.Submitted)
        .OrderBy(static evaluation => evaluation.StartedAt)
        .ThenBy(static evaluation => evaluation.EvaluationId.ToString(), StringComparer.Ordinal).ToArray();

    /// <summary>The submitted deviation of an evaluation, or null when it was never submitted.</summary>
    public EvaluationDeviationView? SubmittedDeviation(Uuid controlId, Uuid evaluationId, Uuid deviationId) =>
        Read(controlId, evaluationId)?.Submissions.SelectMany(static submission => submission.Deviations)
            .LastOrDefault(deviation => deviation.DeviationId == deviationId);
}
