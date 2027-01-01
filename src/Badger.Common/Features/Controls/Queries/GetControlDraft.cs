using Cntryl.Portia;
using Badger.Features.Controls.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Controls.Queries;

[Discriminator("bdgrz.control.draft.get", 1)]
public sealed record GetControlDraft(Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    long? MinimumRevision = null) : IReadOnlyRequest, IRequest<ControlDraftView>, IProgramScopedRequest, ICallable;
