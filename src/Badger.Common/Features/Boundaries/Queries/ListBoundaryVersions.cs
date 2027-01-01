using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Boundaries.Contracts;
using Badger.Features.Boundaries.Models;
namespace Badger.Features.Boundaries.Queries;

[Discriminator("bdgrz.boundary.versions.list", 1)]
public sealed record ListBoundaryVersions(Uuid TenantId, Uuid BoundaryId,
    int? Limit = null, string? Cursor = null, long? MinimumBoundaryRevision = null)
    : IReadOnlyRequest, IRequest<Page<BoundaryVersionView>>, IBoundaryProgramReadRequest, ICallable;
