using Cntryl.Portia;
using Badger.Features.Controls.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Controls.Queries;

[Discriminator("bdgrz.control.version.get", 1)]
public sealed record GetControlVersion(Uuid TenantId, Uuid ProgramId, Uuid ControlId, Uuid VersionId)
    : IReadOnlyRequest, IRequest<ControlVersionView>, IProgramScopedRequest, ICallable;
