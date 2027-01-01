using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Projections;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Controls.Models;
using Badger.Features.Evaluations.Readers;
using Badger.Features.Evidence.Readers;
using Badger.Features.Operations.Readers;
using Badger.Features.Remediation.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.TechnologyInventory.Readers;
using Badger.Features.Work.Commands;
namespace Badger.Features.Controls.Services;

/// <summary>
///     Reports retained operating plans, occurrences, evaluations, corrective work and evidence
///     requests from their authoritative program streams. Cadence plans represent future work;
///     no actor visibility or queue date horizon can hide a retained relationship.
/// </summary>
public sealed class WorkControlImpactContributor(EvidenceRequestReader evidenceRequests,
    FindingReader findings, ControlOperationsReader operatingReader, ControlEvaluationReader evaluationReader)
    : IControlImpactContributor
{
    public string Context => "work";

    public async ValueTask<Result<ControlImpactContribution>> ContributeAsync(
        ControlReadSnapshot subject, IReadOnlyList<ControlChange> changes, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(subject);
        var operations = await operatingReader.ReadAsync(subject.TenantId, subject.ProgramId, ct)
            .ConfigureAwait(false);
        var linkedEvaluations = await evaluationReader.ReadControlAsync(subject.TenantId, subject.ProgramId,
            subject.Id, ct).ConfigureAwait(false);
        var remediation = await findings.ReadAsync(subject.TenantId,
            subject.ProgramId, DateTimeOffset.MinValue, ct).ConfigureAwait(false);
        if (!remediation.IsSuccess)
            return Result<ControlImpactContribution>.Failure(remediation.Error);
        var evidence = await evidenceRequests.ReadAsync(subject.TenantId, subject.ProgramId, ct).ConfigureAwait(false);
        var records = new List<ControlAffectedRecord>();
        foreach (var plan in operations.ReadPlans(subject.Id).History)
            records.Add(new ControlAffectedRecord(subject.TenantId, Context,
                "control_operating_plan", plan.PlanVersionId, plan.ControlVersionId,
                string.Create(CultureInfo.InvariantCulture,
                    $"The {plan.Status} operating plan (revision {plan.Revision}) retains this Control version and cadence: {plan.CadenceDescription}. Review future work after the decision.")));
        foreach (var occurrence in operations.ReadRecordedOccurrences(subject.Id))
            records.Add(new ControlAffectedRecord(subject.TenantId, Context,
                "control_occurrence", occurrence.OccurrenceId, occurrence.ControlVersionId,
                string.Create(CultureInfo.InvariantCulture,
                    $"The {occurrence.State} recorded occurrence (revision {occurrence.Revision}) retains this Control version; preserve its operating history.")));
        foreach (var evaluation in linkedEvaluations)
            records.Add(new ControlAffectedRecord(subject.TenantId, Context,
                "control_evaluation", evaluation.EvaluationId, evaluation.ControlVersionId,
                string.Create(CultureInfo.InvariantCulture,
                    $"The {evaluation.State} evaluation (revision {evaluation.Revision}) retains this Control version; review its applicability after the decision.")));
        foreach (var finding in ControlImpactRelationships.Findings(subject, operations,
                     linkedEvaluations, remediation.Value))
        {
            records.Add(new ControlAffectedRecord(subject.TenantId, Context,
                "finding", finding.FindingId, null,
                string.Create(CultureInfo.InvariantCulture,
                    $"The {finding.Status} finding (revision {finding.Revision}) retains a relationship to this Control.")));
            foreach (var action in finding.CorrectiveActions)
                records.Add(new ControlAffectedRecord(subject.TenantId, Context,
                    "corrective_action", action.ActionId, null,
                    string.Create(CultureInfo.InvariantCulture,
                        $"The {action.Status} corrective action for finding {finding.FindingId} (revision {finding.Revision}) retains a relationship to this Control.")));
        }
        foreach (var request in evidence.ReadAll().Where(request => request.ControlId == subject.Id))
            records.Add(new ControlAffectedRecord(subject.TenantId, Context,
                "evidence_request", request.EvidenceRequestId, null,
                string.Create(CultureInfo.InvariantCulture,
                    $"The {request.Status} evidence request (revision {request.Revision}) retains collection work for this Control.")));
        return ControlImpactRecords.Contribution(Context, records);
    }
}
