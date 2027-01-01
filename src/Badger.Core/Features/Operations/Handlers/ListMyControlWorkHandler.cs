using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Remediation.Services;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Controls.Readers;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Operations.Queries;
using Badger.Features.Operations.Readers;
using Badger.Features.Remediation.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Commands;
namespace Badger.Features.Operations.Handlers;

/// <summary>
///     The acting member's operating responsibilities, held directly or through a team, and their
///     ordered work: due, missed, open, or returned occurrences they own; occurrences awaiting
///     their review; and their open corrective actions. Items order by due date, then
///     materiality, then creation, then source ID (M0-D15).
/// </summary>
public sealed class ListMyControlWorkHandler(ControlReader controls,
    ControlOperationsReader operations, FindingReader findings, OperatingAuthority authority, TimeProvider clock)
    : IRequestHandler<ListMyControlWork, MyControlWorkView>
{
    const int DefaultHorizonDays = 30;

    public async ValueTask<Result<MyControlWorkView>> HandleAsync(
        IRequestContext<ListMyControlWork> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.HorizonDays is < 0 or > ControlCadenceSchedule.MaximumDueWithinDays)
            return Result<MyControlWorkView>.Failure(new RequestError(RequestErrorKind.Validation,
                "The horizon must be between 0 and 365 days."));
        var actor = OperationsActor.From(context.Actor, request.TenantId);
        var today = ControlOperationsSource.Today(clock);
        var horizon = today.AddDays(request.HorizonDays ?? DefaultHorizonDays);
        var ledger = await operations.ReadAsync(request.TenantId, request.ProgramId, ct).ConfigureAwait(false);
        var responsibilities = new List<ControlResponsibilityView>();
        var items = new List<(WorkItemView Item, DateTimeOffset CreatedAt)>();
        foreach (var (controlId, plan, identifier, occurrences) in await ControlOperationsSource
                     .ReadPlannedAsync(controls, ledger, request.TenantId, request.ProgramId, today,
                         horizon, ct).ConfigureAwait(false))
        {
            var owns = await authority.HoldsAsync(request.TenantId, plan.Owner, actor.MemberId, ct)
                .ConfigureAwait(false);
            var backs = await authority.HoldsAsync(request.TenantId, plan.BackupOwner,
                actor.MemberId, ct).ConfigureAwait(false);
            var reviews = plan.ReviewerMemberId == actor.MemberId;
            void Add(string role, OperatingHolder holder) => responsibilities.Add(new(controlId,
                plan.PlanVersionId, role, holder, plan.EffectiveFrom, plan.EffectiveUntil,
                plan.CadenceDescription));
            if (owns)
                Add("owner", plan.Owner);
            if (backs)
                Add("backup_owner", plan.BackupOwner!);
            if (reviews)
                Add("reviewer", new OperatingHolder(OperatingAuthority.MemberHolder, actor.MemberId));
            if (!owns && !backs && !reviews)
                continue;
            foreach (var occurrence in occurrences)
            {
                var opened = occurrence.Reviews.Count > 0 || occurrence.Attestations.Count > 0
                    ? occurrence.Attestations[^1].RecordedAt
                    : DateTimeOffset.MinValue;
                if ((owns || backs) && occurrence.State is ControlOperationStates.Expected or
                        ControlOperationStates.Missed or ControlOperationStates.Open or
                        ControlOperationStates.Returned)
                    items.Add((Item("control_occurrence", occurrence.OccurrenceId, controlId, null,
                        $"Perform {identifier} for {occurrence.PeriodStart:yyyy-MM-dd}",
                        occurrence.DueOn, today, null), opened));
                if (reviews && occurrence.State is ControlOperationStates.Submitted or
                        ControlOperationStates.Deferred)
                    items.Add((Item("occurrence_review", occurrence.OccurrenceId, controlId, null,
                        $"Review {identifier} for {occurrence.PeriodStart:yyyy-MM-dd}",
                        occurrence.DueOn, today, null), opened));
            }
        }
        var remediation = await findings.ReadAsync(request.TenantId,
            request.ProgramId, clock.GetUtcNow(), ct).ConfigureAwait(false);
        if (!remediation.IsSuccess)
            return Result<MyControlWorkView>.Failure(remediation.Error);
        foreach (var finding in remediation.Value.Findings
                     .Where(static finding => finding.Status != FindingStates.Closed))
            foreach (var action in finding.CorrectiveActions.Where(action =>
                         action.OwnerMemberId == actor.MemberId &&
                         action.Status == FindingStates.Open))
                items.Add((Item("corrective_action", action.ActionId, null, finding.FindingId,
                    action.Description, action.DueOn, today,
                    FindingStates.Materiality(finding.Severity)), action.AddedAt));
        var ordered = items
            .OrderBy(static entry => entry.Item.DueOn ?? DateOnly.MaxValue)
            .ThenBy(static entry => MaterialityRank(entry.Item.Materiality))
            .ThenBy(static entry => entry.CreatedAt)
            .ThenBy(static entry => entry.Item.SourceId.ToString(), StringComparer.Ordinal)
            .Select(static entry => entry.Item)
            .ToArray();
        return Result<MyControlWorkView>.Success(new MyControlWorkView(responsibilities, ordered));
    }

    static WorkItemView Item(string kind, Uuid sourceId, Uuid? controlId, Uuid? findingId,
        string summary, DateOnly? dueOn, DateOnly today, string? materiality) =>
        new(kind, sourceId, controlId, findingId, summary, dueOn, dueOn < today, materiality);

    static int MaterialityRank(string? materiality) => materiality switch
    {
        "high" => 0,
        "medium" => 1,
        "low" => 2,
        _ => 3,
    };
}
