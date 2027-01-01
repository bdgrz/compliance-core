using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Controls.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Controls.Queries;

[Discriminator("bdgrz.control.versions.list", 1)]
public sealed record ListControlVersions(Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<ControlVersionView>>, IProgramScopedRequest, ICallable;
