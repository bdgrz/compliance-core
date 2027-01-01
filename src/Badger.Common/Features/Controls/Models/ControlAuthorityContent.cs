using Badger.Features.AccessControl.Contracts;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Controls.Models;

/// <summary>Verified current-scope authority content, separate from immutable historical read reconstruction.</summary>
public sealed record ControlAuthorityContent(ControlAuthorityHeader Header,
    IReadOnlyList<ResponsibilityAssignmentView> Assignments,
    IReadOnlyList<ControlDecisionConstraint> DecisionConstraints,
    ControlPersonOwnerDesignationView? PersonOwner,
    ControlPersonOwner? PersonOwnerBinding = null,
    string? ApprovedContentSha256 = null,
    int? CurrentApplicabilityCount = null);
