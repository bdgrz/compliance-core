using Badger.Features.Programs.Readers;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Readers;
using Badger.Features.Work.Aggregates;
using Badger.Features.Work.Readers;
using Cntryl.Portia;
using Microsoft.Extensions.Logging;

namespace Badger.Features.Work.Services;

/// <summary>Records one item-derived escalation after re-reading the current open source work.</summary>
public sealed partial class WorkEscalationSweep(ITenantDirectoryReader tenants, ITenantActivity activity,
    IProgramDirectoryReader programs, WorkQueueReader queue, IAggregateExecutor executor, TimeProvider clock,
    ILogger<WorkEscalationSweep> logger)
{
    public const string ProcessId = "work-overdue-escalation";

    /// <summary>Time between passes. Escalation is due by calendar day, so a pass an hour keeps it well inside its day.</summary>
    public static TimeSpan Interval { get; } = TimeSpan.FromHours(1);

    public async ValueTask RunOnceAsync(CancellationToken ct)
    {
        string? cursor = null;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        do
        {
            var page = await tenants.ListAsync(200, cursor, ct).ConfigureAwait(false);
            foreach (var tenant in page.Items)
            {
                try
                {
                    await ProcessTenantAsync(tenant.TenantId, tenant.Status == "active", ct).ConfigureAwait(false);
                }
                catch (Exception error) when (!ct.IsCancellationRequested)
                {
                    LogTenantFailed(logger, tenant.TenantId, error);
                }
            }
            cursor = page.NextCursor;
            if (cursor is not null && !seen.Add(cursor))
                throw new InvalidOperationException("The tenant directory repeated an escalation cursor.");
        } while (cursor is not null);
    }

    async ValueTask ProcessTenantAsync(Uuid tenantId, bool listedActive, CancellationToken ct)
    {
        if (!listedActive || !await activity.IsActiveAsync(tenantId, ct).ConfigureAwait(false))
            return;
        string? cursor = null;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        do
        {
            var page = await programs.ListAsync(tenantId, 200, cursor, ct).ConfigureAwait(false);
            foreach (var program in page.Items)
            {
                if (program.TenantId != tenantId)
                    throw new InvalidOperationException("The program directory returned another tenant's work scope.");
                try
                {
                    await ProcessProgramAsync(tenantId, program.ProgramId, ct).ConfigureAwait(false);
                }
                catch (Exception error) when (!ct.IsCancellationRequested)
                {
                    // One unreadable program must not hide overdue work in every later program.
                    LogProgramFailed(logger, tenantId, program.ProgramId, error);
                }
            }
            cursor = page.NextCursor;
            if (cursor is not null && !seen.Add(cursor))
                throw new InvalidOperationException("The program directory repeated an escalation cursor.");
        } while (cursor is not null);
    }

    internal async ValueTask ProcessProgramAsync(Uuid tenantId, Uuid programId, CancellationToken ct)
    {
        var found = await queue.ReadForEscalationAsync(tenantId, programId, null, ct).ConfigureAwait(false);
        if (!found.IsSuccess)
        {
            LogQueueRefused(logger, tenantId, programId, found.Error.Kind, found.Error.Message);
            return;
        }
        foreach (var candidate in found.Value.Entries)
        {
            if (!IsDue(candidate, found.Value.Today))
                continue;
            var current = await queue.ReadForEscalationAsync(tenantId, programId, candidate.Item.WorkItemId, ct).ConfigureAwait(false);
            if (!current.IsSuccess)
            {
                LogQueueRefused(logger, tenantId, programId, current.Error.Kind, current.Error.Message);
                continue;
            }
            // The source may have closed or moved its due date since the program was read.
            if (current.Value.Entries.Count != 1 || !IsDue(current.Value.Entries[0], current.Value.Today))
                continue;
            await EscalateAsync(tenantId, programId, current.Value.Entries[0], current.Value.Today, ct).ConfigureAwait(false);
        }
    }

    async ValueTask EscalateAsync(Uuid tenantId, Uuid programId, WorkQueueEntry entry, DateOnly today, CancellationToken ct)
    {
        var commandId = WorkItemAssignment.AutomaticEscalationId(programId, entry.Item.WorkItemId);
        var request = new AutomaticEscalation(commandId, tenantId, programId, entry.Item.WorkItemId);
        var now = clock.GetUtcNow();
        try
        {
            var escalated = await executor.ExecuteAsync(new WorkItemAssignment(tenantId, programId, entry.Item.WorkItemId),
                owner =>
                {
                    var changed = owner.EscalateAutomatically(commandId, entry.State.Revision,
                        entry.Candidate.SourceId, entry.Candidate.Kind, entry.Candidate.DueOn!.Value, today, now);
                    return changed.IsSuccess && changed.Value
                        ? AggregateOutcome.Commit(changed) : AggregateOutcome.Discard(changed);
                }, new RequestContext<AutomaticEscalation>(request, RequestActor.System), ct).ConfigureAwait(false);
            if (!escalated.IsSuccess)
                LogEscalationRefused(logger, tenantId, programId, entry.Item.WorkItemId, escalated.Error.Message);
        }
        catch (EventStreamConcurrencyException)
        {
            // The next scheduler pass re-reads the source and the winner's current assignment.
        }
    }

    static bool IsDue(WorkQueueEntry entry, DateOnly today) => !entry.State.Escalated && entry.Candidate.DueOn is { } due &&
        today.DayNumber - due.DayNumber >= WorkQueueReader.SystemEscalationDays;

    [LoggerMessage(EventId = 41520, Level = LogLevel.Warning,
        Message = "Overdue work escalation failed for tenant {TenantId}; the next pass retries it.")]
    static partial void LogTenantFailed(ILogger logger, Uuid tenantId, Exception error);

    [LoggerMessage(EventId = 41521, Level = LogLevel.Warning,
        Message = "Overdue work escalation failed for tenant {TenantId} program {ProgramId}; the next pass retries it.")]
    static partial void LogProgramFailed(ILogger logger, Uuid tenantId, Uuid programId, Exception error);

    [LoggerMessage(EventId = 41522, Level = LogLevel.Warning,
        Message = "Overdue work of tenant {TenantId} program {ProgramId} could not be read: {Kind} {Reason}")]
    static partial void LogQueueRefused(ILogger logger, Uuid tenantId, Uuid programId, RequestErrorKind kind, string reason);

    [LoggerMessage(EventId = 41523, Level = LogLevel.Warning,
        Message = "Work item {WorkItemId} of tenant {TenantId} program {ProgramId} was not escalated: {Reason}")]
    static partial void LogEscalationRefused(ILogger logger, Uuid tenantId, Uuid programId, Uuid workItemId, string reason);

    sealed record AutomaticEscalation(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid WorkItemId) : IRequest;
}
