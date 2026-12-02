using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Bdgrz.Compliance.Features.Operations.Models;
using Bdgrz.Compliance.Features.Programs.Contracts;
namespace Bdgrz.Compliance.Features.Operations.Queries;

/// <summary>Lists a control's recorded occurrences and its expected occurrences through a horizon.</summary>
[Discriminator("bdgrz.control.occurrences.list", 1)]
public sealed record ListControlOccurrences(Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    string? State = null, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<ControlOccurrenceView>>, IProgramReadRequest, ICallable;
