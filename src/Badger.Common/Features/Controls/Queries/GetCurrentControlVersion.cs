using Cntryl.Portia;
using Badger.Features.Controls.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Controls.Queries;

[Discriminator("bdgrz.control.version.current.get", 1)]
public sealed record GetCurrentControlVersion(Uuid TenantId, Uuid ProgramId, Uuid ControlId)
    : IReadOnlyRequest, IRequest<ControlVersionView>, IProgramScopedRequest, ICallable;
