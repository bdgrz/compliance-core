using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Operations.Commands;
namespace Badger.Features.Readiness.Models;

/// <summary>An unmet readiness rule with a stable identity across reassessments.</summary>
public sealed record ReadinessGapView(Uuid GapId, string Kind, string Subject, string RuleId,
    string Explanation, IReadOnlyList<ReadinessSourceReference> Sources,
    ReadinessGapPlanView? Plan = null);
