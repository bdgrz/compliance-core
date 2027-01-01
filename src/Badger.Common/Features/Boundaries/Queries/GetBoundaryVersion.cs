using Cntryl.Portia;
using Badger.Features.Boundaries.Contracts;
using Badger.Features.Boundaries.Models;
namespace Badger.Features.Boundaries.Queries;

[Discriminator("bdgrz.boundary.version.get", 1)]
public sealed record GetBoundaryVersion(Uuid TenantId, Uuid BoundaryId, Uuid VersionId,
    long? MinimumBoundaryRevision = null)
    : IReadOnlyRequest, IRequest<BoundaryVersionView>, IBoundaryProgramReadRequest, ICallable;
