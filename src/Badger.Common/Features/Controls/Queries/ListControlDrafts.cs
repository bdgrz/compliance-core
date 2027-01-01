using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Controls.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Controls.Queries;

[Discriminator("bdgrz.control.draft.list", 1)]
public sealed record ListControlDrafts(Uuid TenantId, Uuid ProgramId, int? Limit = null,
    string? Cursor = null) : IReadOnlyRequest, IRequest<Page<ControlDraftView>>, IProgramScopedRequest, ICallable;
