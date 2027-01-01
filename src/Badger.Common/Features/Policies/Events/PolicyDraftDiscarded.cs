using Cntryl.Portia;
using Badger.Features.Policies.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Policies.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Policies.Events;

[Discriminator("bdgrz.policy.draft.discarded", 2)]
public sealed record PolicyDraftDiscarded(Uuid TenantId, Uuid ProgramId, Uuid PolicyId,
    long Revision, string Rationale, ActorReference Actor, DateTimeOffset DiscardedAt) : DomainEvent, IPolicyFact
{
    public OperationProvenance Operation { get; init; } = default!;
    public ImmutableContentRef? FirstResponse { get; init; }
    public ImmutableContentRef? OperationResult { get; init; }
    public PolicyAuthorityHeader Header { get; init; } = default!;
    public ImmutableContentRef Change { get; init; } = default!;
    public ImmutableContentRef Authority { get; init; } = default!;
    public long NativeSequence { get; init; }
}
