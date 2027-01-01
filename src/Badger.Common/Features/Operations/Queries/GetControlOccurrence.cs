using Cntryl.Portia;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Operations.Queries;

[Discriminator("bdgrz.control.occurrence.get", 1)]
public sealed record GetControlOccurrence(Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    Uuid OccurrenceId)
    : IReadOnlyRequest, IRequest<ControlOccurrenceView>, IProgramReadRequest, ICallable;
