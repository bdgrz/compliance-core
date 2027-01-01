using Cntryl.Portia;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Contracts;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Events;
using Badger.Features.Work.Models;
using Badger.Features.Work.Readers;
namespace Badger.Features.Work.Aggregates;

/// <summary>Current accountability for one source-derived work item; complete chronology is external verified history.</summary>
public sealed class WorkItemAssignment : Aggregate
{
    public const string Area = "work-item-assignments";
    public const string Claim = "claim";
    public const string Assign = "assign";
    public const string Reassign = "reassign";
    public const string Delegate = "delegate";
    public const string Escalate = "escalate";

    public WorkItemAssignment(Uuid tenantId, Uuid programId, Uuid workItemId, Uuid selectedLogicalId = default)
        : base(IdFor(programId, workItemId), new EventStreamAddress(tenantId.ToString(), Area, IdFor(programId, workItemId).ToString()))
    {
        TenantId = tenantId;
        ProgramId = programId;
        WorkItemId = workItemId;
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<WorkAssignmentLegacyHistoryImported>(imported =>
        {
            RequireScope(imported.TenantId, imported.ProgramId, imported.WorkItemId);

            LegacyImport = imported;
            (Revision, AssigneeMemberId, Escalated) = (imported.Revision, imported.AssigneeMemberId, imported.Escalated);
        });
        On<WorkItemAssignmentRecorded>(ApplyFact);
        On<WorkItemAssignmentEscalated>(ApplyFact);
        On<WorkItemAutomaticallyEscalated>(ApplyAutomaticEscalation);
    }

    public static Uuid IdFor(Uuid programId, Uuid workItemId) => Uuid.CreateVersion5(programId, $"work-item-assignment:{workItemId}");
    public Uuid TenantId { get; }
    public Uuid ProgramId { get; }
    public Uuid WorkItemId { get; }
    public long Revision { get; private set; }
    public Uuid? AssigneeMemberId { get; private set; }
    public bool Escalated { get; private set; }
    public NativeAcceptance Acceptance { get; }
    public WorkAssignmentLegacyHistoryImported? LegacyImport { get; private set; }
    public IWorkAssignmentFact? Latest { get; private set; }
    public WorkItemAutomaticallyEscalated? AutomaticEscalation { get; private set; }
    internal FirmIndependenceReplayCut ReplayCut { get; } = new();

    public static Uuid AutomaticEscalationId(Uuid programId, Uuid workItemId) =>
        Uuid.CreateVersion5(IdFor(programId, workItemId), "seven-days-overdue");

    public Result<bool> EscalateAutomatically(Uuid commandId, long expectedRevision, Uuid sourceId,
        string sourceKind, DateOnly dueOn, DateOnly observedOn, DateTimeOffset at)
    {
        if (commandId != AutomaticEscalationId(ProgramId, WorkItemId) || sourceId == Uuid.Empty ||
            string.IsNullOrWhiteSpace(sourceKind) || sourceKind.Length > 128 ||
            observedOn != DateOnly.FromDateTime(at.UtcDateTime) || dueOn == default)
            return Result<bool>.Failure(new RequestError(RequestErrorKind.Validation,
                "An automatic escalation requires its exact item-derived identity and current source due date."));
        if (Escalated)
            return Result<bool>.Success(false);
        if (!ReplayCut.Allows(this) || expectedRevision != Revision)
            return Result<bool>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The work assignment changed before its overdue escalation; retry.", true));
        if (observedOn.DayNumber - dueOn.DayNumber < WorkQueueReader.SystemEscalationDays)
            return Result<bool>.Success(false);
        RaiseEvent(new WorkItemAutomaticallyEscalated(TenantId, ProgramId, WorkItemId, Revision + 1,
            commandId, sourceId, sourceKind, dueOn, AssigneeMemberId, at));
        return Result<bool>.Success(true);
    }

    void ApplyAutomaticEscalation(WorkItemAutomaticallyEscalated value)
    {
        RequireScope(value.TenantId, value.ProgramId, value.WorkItemId);

        (Revision, Escalated, AutomaticEscalation) = (value.Revision, true, value);
    }

    public Result Record(OperationProvenance operation, WorkAssignmentEntryView entry, ImmutableContentRef change,
        ImmutableContentRef firstResponse, ImmutableContentRef result, WorkAssignmentLegacyHistoryImported? legacy)
    {
        var cut = ReplayCut.Require(this, Acceptance, operation);
        if (!cut.IsSuccess)
            return cut;
        var revision = legacy?.Revision ?? Revision;
        if (operation.Owner != Stream || operation.FirstOwner != Stream || operation.LogicalId != operation.RootOperationId ||
            operation.OriginalExpectedRevision != (ulong)revision || entry.Revision != revision + 1 ||
            entry.By != operation.Actor || entry.At != operation.AcceptedAt ||
            operation.CommandKind is not (nameof(AssignWorkItem) or nameof(ClaimWorkItem) or nameof(DelegateWorkItem) or nameof(EscalateWorkItem)) ||
            !WorkAssignmentReader.ActionMatches(operation.CommandKind, entry.Action) ||
            entry.Action != Escalate && entry.AssigneeMemberId is null || entry.Action == Escalate && (legacy?.Escalated ?? Escalated))
            return Result.Failure(new RequestError(RequestErrorKind.Conflict, "The accountability change differs from its exact current revision and immutable native command."));
        if (legacy is not null)
        {
            if (Revision != 0 || legacy.ImportedByCommandId != operation.LogicalId || legacy.TenantId != TenantId ||
                legacy.ProgramId != ProgramId || legacy.WorkItemId != WorkItemId)
                return Result.Failure(new RequestError(RequestErrorKind.Conflict, "A legacy import must belong to this first native operation."));
            RaiseEvent(legacy);
        }
        if (entry.Action == Escalate)
            RaiseEvent(new WorkItemAssignmentEscalated(TenantId, ProgramId, WorkItemId, entry.Revision,
                AssigneeMemberId, true, change, operation, firstResponse, result));
        else
            RaiseEvent(new WorkItemAssignmentRecorded(TenantId, ProgramId, WorkItemId, entry.Revision,
                entry.AssigneeMemberId, Escalated, change, operation, firstResponse, result));
        return Result.Success;
    }

    void ApplyFact<T>(T value) where T : DomainEvent, IWorkAssignmentFact
    {
        RequireScope(value.TenantId, value.ProgramId, value.WorkItemId);
        Acceptance.Observe(value);

        (Revision, AssigneeMemberId, Escalated, Latest) = (value.Revision, value.AssigneeMemberId, value.Escalated, value);
    }

    protected override void Apply(DomainEvent ev)
    {
        if (!ev.Metadata.IsAudit)
            ReplayCut.Observe(ev);
        base.Apply(ev);
    }

    void RequireScope(Uuid tenantId, Uuid programId, Uuid workItemId)
    {
        if (tenantId != TenantId || programId != ProgramId || workItemId != WorkItemId)
            throw new InvalidOperationException("Work assignment scope differs from its owning native stream.");
    }
}
