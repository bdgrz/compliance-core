using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Controls.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Controls.Queries;

[Discriminator("bdgrz.control.draft.revisions.list", 1)]
public sealed record ListControlDraftRevisions(Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    int? Limit = null, string? Cursor = null, long? MinimumControlDraftRevision = null)
    : IReadOnlyRequest, IRequest<Page<ControlDraftRevisionView>>, IProgramScopedRequest, ICallable;
