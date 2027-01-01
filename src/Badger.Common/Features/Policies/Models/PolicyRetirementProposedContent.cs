using Cntryl.Portia;
using Badger.Features.Policies.Contracts;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Policies.Models;

public sealed record PolicyRetirementProposedContent(Uuid TenantId, Uuid ProgramId, Uuid PolicyId,
    long Revision, long Version, DateOnly EffectiveUntil, string Rationale,
    ActorReference Actor, Uuid ActorMemberId, DateTimeOffset ProposedAt) : IPolicyMutationContent;
