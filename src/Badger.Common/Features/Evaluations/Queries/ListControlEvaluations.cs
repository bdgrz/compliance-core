using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Evaluations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Evaluations.Queries;

/// <summary>Lists a control's evaluations, newest first, optionally filtered by state.</summary>
[Discriminator("bdgrz.control.evaluations.list", 1)]
public sealed record ListControlEvaluations(Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    string? State = null, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<ControlEvaluationView>>, IProgramReadRequest, ICallable;
