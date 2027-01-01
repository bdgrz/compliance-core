using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessReviews.Models;

/// <summary>An attributable replacement for one launch-frozen responsibility.</summary>
public sealed record AccessReviewResponsibilityReassignmentView(Uuid ReassignmentId,
    string Responsibility, Uuid ItemId, Uuid PreviousMemberId, Uuid AssignedMemberId,
    string Reason, ActorReference ReassignedBy, DateTimeOffset ReassignedAt,
    string? DelegationReason = null);
