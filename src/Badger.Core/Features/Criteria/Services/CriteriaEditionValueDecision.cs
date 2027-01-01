using Badger.Features.Criteria.Models;

namespace Badger.Features.Criteria.Services;

sealed record CriteriaEditionValueDecision(bool Accepted, string? Reason, CriteriaEditionValueDecisionEvidence Evidence);
