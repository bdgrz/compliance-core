using Cntryl.Portia;
using Badger.Features.Boundaries.Contracts;
using Badger.Features.Boundaries.Models;
namespace Badger.Features.Boundaries.Queries;

[Discriminator("bdgrz.boundary.version.effective.get", 1)]
public sealed record GetEffectiveBoundaryVersion(Uuid TenantId, Uuid BoundaryId,
    DateOnly EffectiveOn, long? MinimumBoundaryRevision = null)
    : IReadOnlyRequest, IRequest<BoundaryVersionView>, IBoundaryProgramReadRequest, ICallable;
