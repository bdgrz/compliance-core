using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.Readiness.Models;

/// <summary>Management's attributable decision on one assessment; never an audit opinion.</summary>
public sealed record ReadinessDecisionView(Uuid DecisionId, Uuid AssessmentId, string Outcome,
    string Rationale, Uuid DeciderMemberId, ActorReference DecidedBy, DateTimeOffset DecidedAt,
    Uuid? SeparationOfDutiesWaiverId);
