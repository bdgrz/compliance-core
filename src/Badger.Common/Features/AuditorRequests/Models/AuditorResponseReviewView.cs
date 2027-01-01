using Cntryl.Portia;
using Badger.Features.Retention.Models;
namespace Badger.Features.AuditorRequests.Models;

/// <summary>An attributable internal review decision for one exact response version.</summary>
public sealed record AuditorResponseReviewView(
    string Outcome,
    string Rationale,
    Uuid ReviewerMemberId,
    string ReviewerDisplay,
    DateTimeOffset ReviewedAt);
