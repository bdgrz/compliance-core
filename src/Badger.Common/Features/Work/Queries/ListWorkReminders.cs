using Cntryl.Portia;
using Badger.Features.Programs.Contracts;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Models;
namespace Badger.Features.Work.Queries;

/// <summary>
///     The acting member's in-product reminders: one per assigned item due today or overdue, and,
///     for program managers, one per escalated item. Reminders cannot be opted out of.
/// </summary>
[Discriminator("bdgrz.work.reminders.list", 1)]
public sealed record ListWorkReminders(Uuid TenantId, Uuid ProgramId)
    : IReadOnlyRequest, IRequest<IReadOnlyList<WorkReminderView>>, IProgramReadRequest, ICallable;
