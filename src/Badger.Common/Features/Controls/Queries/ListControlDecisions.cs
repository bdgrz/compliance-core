using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Controls.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Controls.Queries;

[Discriminator("bdgrz.control.decisions.list", 1)]
public sealed record ListControlDecisions(Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<ControlDecisionView>>, IProgramScopedRequest, ICallable;
