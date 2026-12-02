using Cntryl.Portia;
using Bdgrz.Compliance.Features.Programs.Contracts;
using Bdgrz.Compliance.Features.Work.Commands;
using Bdgrz.Compliance.Features.Work.Models;
namespace Bdgrz.Compliance.Features.Work.Queries;

/// <summary>
///     Lists the acting member's visible work in one program, derived from source workflows.
///     <c>Scope</c> is mine (default), team, unassigned, escalated, or all. Work the actor may not
///     act on, assign, or oversee is absent from items and counts. Search optionally matches
///     visible summary, reason, or kind, ignoring case; scoped counts include only matching work.
/// </summary>
[Discriminator("bdgrz.work.list", 1)]
public sealed record ListWork(Uuid TenantId, Uuid ProgramId, string? Scope = null,
    int? HorizonDays = null, string? Search = null) : IReadOnlyRequest, IRequest<WorkQueueView>, IProgramReadRequest, ICallable;
