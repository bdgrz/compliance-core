using Cntryl.Portia;
using Badger.Features.Policies.Contracts;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Policies.Models;

public sealed record PolicyRetiredContent(Uuid TenantId, Uuid ProgramId, Uuid PolicyId,
    long Revision, long Version, Uuid DecisionId, Uuid AcceptedReviewDecisionId,
    DateOnly EffectiveUntil, string Rationale, ActorReference Actor, Uuid ActorMemberId,
    DateTimeOffset DecidedAt, Uuid? SeparationOfDutiesWaiverId) : IPolicyMutationContent;
