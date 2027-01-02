using Cntryl.Portia;
using Badger.Features.Risks.Aggregates;
using Badger.Features.SourceUse.Models;
namespace Badger.Features.Risks.Models;

/// <summary>A verified risk decision of its evaluation, or the reason it cannot be verified.</summary>
sealed record LoadedRiskDecision(RiskEvaluation? Owner, RiskDecision? Decision, RiskDecisionIntent? Intent,
    IReadOnlyList<SourceUseRequirement>? Requirements, RequestError? Error)
{
    public static LoadedRiskDecision Failed(RequestError error) => new(null, null, null, null, error);
}
