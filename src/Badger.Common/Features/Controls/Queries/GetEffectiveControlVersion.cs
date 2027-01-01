using Cntryl.Portia;
using Badger.Features.Controls.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Controls.Queries;

[Discriminator("bdgrz.control.version.effective.get", 1)]
public sealed record GetEffectiveControlVersion(Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    DateOnly EffectiveOn)
    : IReadOnlyRequest, IRequest<ControlVersionView>, IProgramScopedRequest, ICallable;
