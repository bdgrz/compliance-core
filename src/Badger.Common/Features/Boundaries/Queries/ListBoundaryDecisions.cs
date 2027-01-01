using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Boundaries.Contracts;
using Badger.Features.Boundaries.Models;
namespace Badger.Features.Boundaries.Queries;

[Discriminator("bdgrz.boundary.decisions.list", 1)]
public sealed record ListBoundaryDecisions(Uuid TenantId, Uuid BoundaryId,
    int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<BoundaryDecisionView>>, IBoundaryProgramReadRequest, ICallable;
