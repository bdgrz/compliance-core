using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Retention.Models;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Readiness.Models;

/// <summary>
///     A reproducible readiness assessment: rule version, as-of time, exact inputs and their
///     fingerprint, per-criterion findings, gaps with their current plan, and any management
///     decision and Type I entry decision. Revision is the program readiness ledger revision at read time.
/// </summary>
public sealed record ReadinessAssessmentView(Uuid TenantId, Uuid ProgramId, Uuid AssessmentId,
    long Revision, string RuleVersion, DateTimeOffset AsOf, Uuid? EditionId,
    string InputFingerprint, IReadOnlyList<ReadinessInputView> Inputs,
    IReadOnlyList<ReadinessFindingView> Findings, IReadOnlyList<ReadinessGapView> Gaps,
    int RuleMetCount, int GapCount, ActorReference RunBy, DateTimeOffset RunAt,
    ReadinessDecisionView? Decision, TypeIEntryDecisionView? TypeIEntryDecision = null)
{
    public ReadinessCompleteness Completeness => new(
        Inputs.All(static input => input.Status == "assessed"),
        Inputs.Any(static input => input.Status != "assessed") ? "incomplete" : Gaps.Count > 0 ? "not_ready" : "ready",
        Inputs.Where(static input => input.Status != "assessed")
            .Select(static input => new ReadinessIncompleteInput(input.Family, input.Status, input.Explanation)).ToArray());

    public IReadOnlyList<ReadinessAccessReviewScopeView> AccessReviewScopes { get; init; } = [];
}
