using Cntryl.Portia;
using Badger.Features.Policies.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Policies.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Policies.Events;

[Discriminator("bdgrz.policy.retired", 2)]
public sealed record PolicyRetired(Uuid TenantId, Uuid ProgramId, Uuid PolicyId,
    long Revision, long Version, Uuid DecisionId, Uuid AcceptedReviewDecisionId,
    DateOnly EffectiveUntil, string Rationale, ActorReference Actor, Uuid ActorMemberId,
    DateTimeOffset DecidedAt, Uuid? SeparationOfDutiesWaiverId) : DomainEvent, IPolicyFact
{
    public OperationProvenance Operation { get; init; } = default!;
    public ImmutableContentRef? FirstResponse { get; init; }
    public ImmutableContentRef? OperationResult { get; init; }
    public PolicyAuthorityHeader Header { get; init; } = default!;
    public ImmutableContentRef Change { get; init; } = default!;
    public ImmutableContentRef Authority { get; init; } = default!;
    public long NativeSequence { get; init; }
}
