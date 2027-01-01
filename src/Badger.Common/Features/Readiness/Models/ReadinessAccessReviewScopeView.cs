using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.NamedRecords.Contracts;
namespace Badger.Features.Readiness.Models;

/// <summary>The immutable access-review scope for one system instance at an assessment's as-of time.</summary>
public sealed record ReadinessAccessReviewScopeView(Uuid SystemInstanceId, string Status,
    bool ReviewOverdue, AccessReviewScopeDecisionView? EffectiveDecision);
