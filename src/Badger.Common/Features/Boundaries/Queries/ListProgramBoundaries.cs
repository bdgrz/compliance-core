using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Boundaries.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Boundaries.Queries;

[Discriminator("bdgrz.boundary.program.list", 1)]
public sealed record ListProgramBoundaries(Uuid TenantId, Uuid ProgramId,
    int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<BoundaryView>>, IProgramReadRequest, ICallable;
