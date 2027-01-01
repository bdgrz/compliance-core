using Cntryl.Portia;
using Badger.Features.Responsibilities.Models;
namespace Badger.Features.Commitments.Models;

public sealed record CommitmentAuthorityContent(CommitmentAuthorityHeader Header, IReadOnlyList<Uuid> PendingAuthorMemberIds,
    IReadOnlyList<ResponsibilityAssignmentView> Assignments, IReadOnlyList<CommitmentDecisionConstraint> DecisionConstraints);
