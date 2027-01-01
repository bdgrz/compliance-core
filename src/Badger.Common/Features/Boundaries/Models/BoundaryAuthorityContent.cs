using Cntryl.Portia;
using Badger.Features.Responsibilities.Models;
namespace Badger.Features.Boundaries.Models;

public sealed record BoundaryAuthorityContent(BoundaryAuthorityHeader Header,
    IReadOnlyList<ResponsibilityAssignmentView> Assignments, IReadOnlyList<BoundaryDecisionConstraint> DecisionConstraints)
{
    public IReadOnlyList<Uuid> DraftAuthorMemberIds { get; init; } = [];
}
