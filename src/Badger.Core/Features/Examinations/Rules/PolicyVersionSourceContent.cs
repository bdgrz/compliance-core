using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Policies.Models;
namespace Badger.Features.Examinations.Rules;

sealed record PolicyVersionSourceContent(Uuid TenantId, Uuid ProgramId, Uuid PolicyId,
    string Identifier, long Version, long Revision, bool Major, PolicyContent Content,
    string ContentSha256, DateOnly EffectiveFrom, long? PredecessorVersion,
    Uuid ApprovalDecisionId, Uuid AcceptedReviewDecisionId, ActorReference ApprovedBy,
    DateTimeOffset ApprovedAt, string? ImpactDigest, Uuid? SeparationOfDutiesWaiverId,
    PolicyDecisionView ApprovalDecision, PolicyDecisionView AcceptedReviewDecision,
    IReadOnlyList<PolicyDecisionView> PeriodicReviews);
