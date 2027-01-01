using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Readiness.Models;

public sealed record ReadinessAssessmentSummaryView(Uuid AssessmentId, string RuleVersion,
    DateTimeOffset AsOf, int RuleMetCount, int GapCount, ActorReference RunBy,
    DateTimeOffset RunAt, string? DecisionOutcome);
