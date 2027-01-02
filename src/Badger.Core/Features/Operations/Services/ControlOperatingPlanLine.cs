using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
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
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Events;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Operations.Services;

/// <summary>
///     The plan versions of one control and their current states, folded from the facts of a
///     <see cref="ControlOperatingPlan" /> and the immutable content they reference. Approval supersedes the earlier
///     approved version and closes its effective interval at the new version's start. A proposal that replaces the pending
///     version ends that version without it ever taking effect.
/// </summary>
public sealed class ControlOperatingPlanLine
{
    readonly List<ControlOperatingPlanView> _plans = [];
    readonly Dictionary<Uuid, ControlOperatingPlanApproved> _approvals = [];

    ControlOperatingPlanLine(Uuid controlId) => ControlId = controlId;

    /// <summary>The control this line plans.</summary>
    public Uuid ControlId { get; }

    /// <summary>The logical revision of the line when it was read.</summary>
    public long Revision { get; private set; }

    /// <summary>Every plan version in proposal order.</summary>
    public IReadOnlyList<ControlOperatingPlanView> Plans => _plans;

    /// <summary>The approval fact of each approved plan version, by plan version id.</summary>
    public IReadOnlyDictionary<Uuid, ControlOperatingPlanApproved> Approvals => _approvals;

    /// <summary>The line of a control that has no plan yet.</summary>
    public static ControlOperatingPlanLine Empty(Uuid controlId) => new(controlId);

    /// <summary>Folds the facts of a hydrated plan line, reading each fact's immutable content.</summary>
    public static async Task<ControlOperatingPlanLine> ReadAsync(ControlOperatingPlan plan,
        IDomainEventReader events, IImmutableContentStore content, Uuid tenantId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(content);
        if (tenantId != plan.TenantId)
            throw new ImmutableContentIntegrityException("The operating composition belongs to another tenant.");
        var line = new ControlOperatingPlanLine(plan.ControlId) { Revision = plan.Revision };
        foreach (var fact in await ControlOperatingPlanHistory.ReadAsync(events, plan, ct).ConfigureAwait(false))
            switch (fact)
            {
                case ControlOperatingPlanProposed proposed:
                    var body = await ControlOperatingContent.ReadAsync<ControlOperatingPlanView>(content,
                        tenantId, proposed.PlanContent, ct).ConfigureAwait(false);
                    if (proposed.PlanContent.Schema != ControlOperatingContent.PlanSchema || body.TenantId != tenantId ||
                        body.ProgramId != plan.ProgramId || body.ControlId != plan.ControlId ||
                        body.PlanVersionId != proposed.Operation.LogicalId || body.Revision != proposed.Revision ||
                        body.Status != ControlOperationStates.PendingApproval || body.ProposedBy != proposed.Operation.Actor ||
                        body.ProposedAt != proposed.Operation.AcceptedAt || body.ProposerMemberId.ToString() != proposed.Operation.Actor.Id ||
                        body.ExpectedEvidence is null || line._plans.Any(value => value.PlanVersionId == body.PlanVersionId))
                        throw new ImmutableContentIntegrityException("The immutable operating plan differs from its native source scope, identity or original attribution.");
                    if (proposed.ReplacedPlanVersionId != line.Pending?.PlanVersionId)
                        throw new ImmutableContentIntegrityException("The operating proposal differs from the exact pending native version it replaces.");
                    line.Replace(proposed.ReplacedPlanVersionId);
                    line._plans.Add(body);
                    break;
                case ControlOperatingPlanApproved approved:
                    if (approved.ReassignmentsManifest.Schema != ControlOperatingContent.ReassignmentsSchema ||
                        line.Pending?.PlanVersionId != approved.PlanVersionId || approved.ApprovedBy != approved.Operation.Actor ||
                        approved.ApproverMemberId.ToString() != approved.Operation.Actor.Id)
                        throw new ImmutableContentIntegrityException("The operating approval differs from its exact pending native version or actor.");
                    line.Approve(approved, await ControlOperatingContent
                        .ReadAsync<IReadOnlyList<OccurrenceReassignmentView>>(content, tenantId,
                            approved.ReassignmentsManifest, ct).ConfigureAwait(false));
                    break;
            }

        return line;
    }

    /// <summary>The latest approved plan version.</summary>
    public ControlOperatingPlanView? Current =>
        _plans.LastOrDefault(static plan => plan.Status == ControlOperationStates.Approved);

    /// <summary>The plan version awaiting approval.</summary>
    public ControlOperatingPlanView? Pending =>
        _plans.LastOrDefault(static plan => plan.Status == ControlOperationStates.PendingApproval);

    /// <summary>One plan version.</summary>
    public ControlOperatingPlanView? Find(Uuid planVersionId) =>
        _plans.Find(plan => plan.PlanVersionId == planVersionId);

    /// <summary>The approved or superseded plan whose effective interval contains the date.</summary>
    public ControlOperatingPlanView? PlanOn(DateOnly date) => _plans.LastOrDefault(plan =>
        plan.Status is ControlOperationStates.Approved or ControlOperationStates.Superseded &&
        plan.EffectiveFrom <= date && (plan.EffectiveUntil is null || date < plan.EffectiveUntil));

    /// <summary>The current, pending and historical versions as the plan set view.</summary>
    public ControlOperatingPlanSetView ToSetView() => new(ControlId, Revision, Current, Pending, _plans.ToArray());

    void Replace(Uuid? planVersionId)
    {
        var index = _plans.FindIndex(plan => plan.PlanVersionId == planVersionId);
        if (index >= 0)
            _plans[index] = _plans[index] with { Status = ControlOperationStates.Replaced };
    }

    void Approve(ControlOperatingPlanApproved approved, IReadOnlyList<OccurrenceReassignmentView> reassignments)
    {
        for (var index = 0; index < _plans.Count; index++)
        {
            var plan = _plans[index];
            if (plan.Status == ControlOperationStates.Approved && plan.PlanVersionId != approved.PlanVersionId)
                _plans[index] = plan with { Status = ControlOperationStates.Superseded };
        }

        var pendingIndex = _plans.FindIndex(plan => plan.PlanVersionId == approved.PlanVersionId);
        var pending = _plans[pendingIndex];
        for (var index = 0; index < _plans.Count; index++)
        {
            var plan = _plans[index];
            if (plan.Status == ControlOperationStates.Superseded && plan.EffectiveUntil is null)
                _plans[index] = plan with { EffectiveUntil = pending.EffectiveFrom };
        }

        _plans[pendingIndex] = pending with
        {
            Status = ControlOperationStates.Approved,
            Revision = approved.Revision,
            ApprovedBy = approved.ApprovedBy,
            ApprovedAt = approved.ApprovedAt,
            ApprovalRationale = approved.Rationale,
            ApprovalSeparationOfDutiesWaiverId = approved.SeparationOfDutiesWaiverId,
            Reassignments = reassignments,
        };
        _approvals[approved.PlanVersionId] = approved;
    }
}
