using Cntryl.Portia;
using Badger.Features.Controls.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Controls.Queries;

[Discriminator("bdgrz.control.draft.revision.get", 1)]
public sealed record GetControlDraftRevision(Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    long Revision) : IReadOnlyRequest, IRequest<ControlDraftRevisionView>, IProgramScopedRequest, ICallable;
