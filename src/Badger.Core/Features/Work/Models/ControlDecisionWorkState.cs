using Cntryl.Portia;
using Badger.Features.Responsibilities.Models;
namespace Badger.Features.Work.Models;

public sealed record ControlDecisionWorkState(Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    string Identifier, long Revision, bool IsApproved, bool HasOpenDraft, bool IsRetirement,
    Uuid? PendingTargetId, Uuid? PendingAuthorMemberId, Uuid? AcceptedReviewDecisionId,
    Uuid? AcceptedReviewerMemberId, Uuid? LatestReviewDecisionId,
    DateTimeOffset? PendingDecisionChangedAt, ResponsibilityAssignmentView[] Assignments);
