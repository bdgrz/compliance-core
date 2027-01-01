using System.Globalization;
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
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Models;
using Badger.Features.Work.Queries;
using Badger.Features.Work.Readers;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Work.Handlers;

/// <summary>
///     Derives in-product reminders from the actor's current queue at read time: a due reminder on
///     the due date, an overdue reminder once overdue, and an escalated reminder for program
///     managers. Each reminder's identity is stable, so reads never duplicate one, and completed
///     source work leaves no reminder behind.
/// </summary>
public sealed class ListWorkRemindersHandler(WorkQueueReader queue)
    : IRequestHandler<ListWorkReminders, IReadOnlyList<WorkReminderView>>
{
    public async ValueTask<Result<IReadOnlyList<WorkReminderView>>> HandleAsync(
        IRequestContext<ListWorkReminders> context, CancellationToken ct)
    {
        var request = context.Request;
        var actor = OperationsActor.From(context.Actor, request.TenantId);
        var read = await queue.ReadAsync(request.TenantId, request.ProgramId, actor,
            WorkQueueReader.DefaultHorizonDays, ct).ConfigureAwait(false);
        if (!read.IsSuccess)
            return Result<IReadOnlyList<WorkReminderView>>.Failure(read.Error);
        var snapshot = read.Value;
        var today = snapshot.Today;
        var reminders = new List<WorkReminderView>();
        foreach (var item in snapshot.Entries.Select(static entry => entry.Item))
        {
            if (item.DueOn is not { } due)
                continue;
            var daysOverdue = Math.Max(0, today.DayNumber - due.DayNumber);
            if (item.AssigneeMemberId == actor.MemberId && due <= today)
                reminders.Add(Reminder(due < today ? "overdue" : "due", item, due, daysOverdue));
            else if (snapshot.ActorManages && item.Escalated)
                reminders.Add(Reminder("escalated", item, due, daysOverdue));
        }
        return Result<IReadOnlyList<WorkReminderView>>.Success(reminders);
    }

    static WorkReminderView Reminder(string kind, WorkQueueItemView item, DateOnly due,
        int daysOverdue) => new(Uuid.CreateVersion5(item.WorkItemId,
            $"reminder:{kind}:{due.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}"), kind,
        item.WorkItemId, item.Summary, due, daysOverdue, item.ActionPath);
}
