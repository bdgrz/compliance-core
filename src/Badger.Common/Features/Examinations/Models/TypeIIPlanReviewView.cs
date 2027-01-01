using Cntryl.Portia;
using Badger.Features.Retention.Models;
namespace Badger.Features.Examinations.Models;

/// <summary>An independent review decision on one exact immutable operating-plan version.</summary>
public sealed record TypeIIPlanReviewView(
    int PlanVersion,
    string Outcome,
    string Comments,
    Uuid ReviewerMemberId,
    string ReviewerDisplay,
    DateTimeOffset ReviewedAt);
