using Cntryl.Portia;
using Badger.Features.Boundaries.Contracts;
using Badger.Features.Boundaries.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.Boundaries.Queries;

[Discriminator("bdgrz.boundary.decision.get", 1)]
public sealed record GetBoundaryDecision(Uuid TenantId, Uuid BoundaryId, Uuid DecisionId)
    : IReadOnlyRequest, IRequest<BoundaryDecisionView>, IBoundaryProgramReadRequest, ICallable;
