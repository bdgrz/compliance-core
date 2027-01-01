using Cntryl.Portia;
using Badger.Features.Boundaries.Contracts;
using Badger.Features.Boundaries.Models;
namespace Badger.Features.Boundaries.Queries;

[Discriminator("bdgrz.boundary.get", 1)]
public sealed record GetBoundary(Uuid TenantId, Uuid BoundaryId, long? MinimumRevision = null)
    : IReadOnlyRequest, IRequest<BoundaryView>, IBoundaryProgramReadRequest, ICallable;
