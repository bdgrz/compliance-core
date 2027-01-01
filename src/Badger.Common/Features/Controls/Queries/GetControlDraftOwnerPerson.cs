using Cntryl.Portia;
using Badger.Features.Controls.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Controls.Queries;

[Discriminator("bdgrz.control.draft.owner_person.get", 1)]
public sealed record GetControlDraftOwnerPerson(Uuid TenantId, Uuid ProgramId, Uuid ControlId)
    : IReadOnlyRequest, IRequest<ControlDraftOwnerPersonView>, IProgramScopedRequest, ICallable;
