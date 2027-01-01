using Cntryl.Portia;
using Badger.Features.Retention.Models;
namespace Badger.Features.Changes.Models;

/// <summary>An independent disposition of description review by exact successor or no-change decision.</summary>
public sealed record SignificantChangeSystemDescriptionDecisionView(
    int ContentVersion,
    string Decision,
    Uuid DecisionId,
    string Rationale,
    Uuid DecidedByMemberId,
    string DecidedByDisplay,
    DateTimeOffset DecidedAt);
