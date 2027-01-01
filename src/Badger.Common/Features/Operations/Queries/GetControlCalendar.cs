using Cntryl.Portia;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Operations.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.operations.get-control-calendar", 1)]
public sealed record GetControlCalendar(Uuid TenantId, Uuid ProgramId, DateOnly FromDate, DateOnly ThroughDate)
    : IRequest<ControlCalendarView>, IProgramReadRequest, ICallable;
