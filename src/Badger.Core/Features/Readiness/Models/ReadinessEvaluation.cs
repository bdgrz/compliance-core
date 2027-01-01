using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.Readiness.Models;

/// <summary>The deterministic output of <see cref="ReadinessRules" /> for one set of inputs.</summary>
public sealed record ReadinessEvaluation(IReadOnlyList<ReadinessInputView> Inputs,
    IReadOnlyList<ReadinessFindingView> Findings, IReadOnlyList<ReadinessGapView> Gaps,
    string InputFingerprint)
{
    public ReadinessCompleteness Completeness => ReadinessCompletenessRules.Evaluate(Inputs, Gaps);

    public IReadOnlyList<ReadinessAccessReviewScopeView> AccessReviewScopes { get; init; } = [];
}
