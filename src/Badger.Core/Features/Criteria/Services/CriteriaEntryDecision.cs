using Badger.Features.Criteria.Models;

namespace Badger.Features.Criteria.Services;

sealed record CriteriaEntryDecision(bool Accepted, string? Reason, CriteriaEntryDecisionEvidence Evidence);
