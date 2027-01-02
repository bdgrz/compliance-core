using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Risks.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Risks.Projections;

/// <summary>
///     A program's risk governance composed from the governance, treatment line and action owners of its risks. The
///     query surface is the read model every consumer of the former program-wide ledger uses.
/// </summary>
public sealed class RiskGovernanceSnapshot(Uuid tenantId, Uuid programId,
    IReadOnlyDictionary<Uuid, RiskGovernanceRecord> risks)
{
    /// <summary>The revision of the risk's governance stream; zero when it has no facts.</summary>
    public long RevisionOf(Uuid riskId) => Record(riskId).Revision;

    /// <summary>The current owner of the risk, or null.</summary>
    public RiskOwnerView? OwnerOf(Uuid riskId) => Record(riskId).Owner;

    /// <summary>Whether an independently accepted control treatment is in force.</summary>
    public bool HasAcceptedControlTreatment(Uuid riskId) => AcceptedControlTreatment(riskId) is not null;

    /// <summary>The first independently accepted control treatment in force, or null.</summary>
    public RiskControlTreatmentView? AcceptedControlTreatment(Uuid riskId) =>
        Record(riskId).Treatments.FirstOrDefault(static treatment => treatment.Status == RiskStates.TreatmentAccepted);

    /// <summary>The control treatment with this identity, or null.</summary>
    public RiskControlTreatmentView? FindTreatment(Uuid riskId, Uuid treatmentId) =>
        Record(riskId).Treatments.FirstOrDefault(item => item.TreatmentId == treatmentId);

    /// <summary>Every proposed or accepted treatment assertion that names the control.</summary>
    public IReadOnlyList<RiskControlTreatmentView> TreatmentsForControl(Uuid controlId) =>
    [
        .. risks.Values.SelectMany(static risk => risk.Treatments)
            .Where(treatment => treatment.ControlId == controlId &&
                treatment.Status is RiskStates.TreatmentProposed or RiskStates.TreatmentAccepted),
    ];

    /// <summary>Every control-treatment assertion currently awaiting independent review.</summary>
    public IReadOnlyList<RiskControlTreatmentView> PendingControlTreatments() =>
    [
        .. risks.Values.SelectMany(static risk => risk.Treatments)
            .Where(static treatment => treatment.Status == RiskStates.TreatmentProposed),
    ];

    /// <summary>The governance view of the risk with action overdue state and trigger status evaluated at read time.</summary>
    public RiskGovernanceView View(Uuid riskId, IReadOnlyList<RiskAssessmentView> assessments, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(assessments);
        var risk = Record(riskId);
        var actions = risk.Actions.Select(action => action with { Overdue = IsOverdue(action, today) }).ToArray();
        return new RiskGovernanceView(tenantId, programId, riskId, risk.Revision, risk.Owner,
            risk.Treatments.ToArray(), [.. risk.Triggers.Select(trigger => WithStatus(trigger, assessments))], actions,
            ActionStatus(actions));
    }

    /// <summary>Every treatment action in the program, in the order added per risk.</summary>
    public IReadOnlyList<RiskTreatmentActionView> Actions() => [.. risks.Values.SelectMany(static risk => risk.Actions)];

    /// <summary>The action, or null.</summary>
    public RiskTreatmentActionView? FindAction(Uuid riskId, Uuid actionId) =>
        Record(riskId).Actions.FirstOrDefault(item => item.ActionId == actionId);

    /// <summary>The member who submitted the completion, or null.</summary>
    public Uuid? SubmitterMemberId(Uuid riskId, Uuid actionId, Uuid submissionId) =>
        Record(riskId).Submitters.TryGetValue((actionId, submissionId), out var memberId) ? memberId : null;

    /// <summary>Triggers not yet answered by a residual assessment recorded after them.</summary>
    public IReadOnlyList<RiskReassessmentTriggerView> OpenTriggers(Uuid riskId,
        IReadOnlyList<RiskAssessmentView> assessments)
    {
        ArgumentNullException.ThrowIfNull(assessments);
        return
        [
            .. Record(riskId).Triggers.Select(trigger => WithStatus(trigger, assessments))
                .Where(static trigger => trigger.Status == "open"),
        ];
    }

    RiskGovernanceRecord Record(Uuid riskId) => risks.GetValueOrDefault(riskId) ?? RiskGovernanceRecord.Empty;

    static bool IsOverdue(RiskTreatmentActionView action, DateOnly today) =>
        action.Status is not (RiskStates.ActionCompleted or RiskStates.ActionCancelled) && action.DueOn < today;

    static string ActionStatus(RiskTreatmentActionView[] actions)
    {
        var active = actions.Where(static action => action.Status != RiskStates.ActionCancelled).ToArray();
        return active.Length == 0 ? "none"
        : active.All(static action => action.Status == RiskStates.ActionCompleted) ? "completed"
        : active.Any(static action => action.Overdue) ? "overdue"
        : "in_progress";
    }

    static RiskReassessmentTriggerView WithStatus(RiskReassessmentTriggerView trigger,
        IReadOnlyList<RiskAssessmentView> assessments) => trigger with
        {
            Status = assessments.Any(assessment => assessment.Phase == RiskEvaluation.Residual &&
                assessment.AssessedAt > trigger.RaisedAt)
            ? "resolved"
            : "open",
        };
}
