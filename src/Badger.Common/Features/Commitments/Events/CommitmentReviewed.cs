using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.Commitments.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Commitments.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Commitments.Events;

[Discriminator("bdgrz.commitment.reviewed", 2)]
public sealed record CommitmentReviewed(Uuid TenantId, Uuid ProgramId, Uuid DraftId, long Revision, Uuid DecisionId, string Outcome,
    long? Version, DateOnly? EffectiveFrom, Uuid ActorMemberId, string ActorDisplay, DateTimeOffset DecidedAt,
    Uuid? SeparationOfDutiesWaiverId = null, string? SourceVerification = null) : DomainEvent, ICommitmentFact
{
    public OperationProvenance Operation { get; init; } = default!;
    public ImmutableContentRef? FirstResponse { get; init; }
    public ImmutableContentRef? OperationResult { get; init; }
    public CommitmentAuthorityHeader Header { get; init; } = default!;
    public ImmutableContentRef Change { get; init; } = default!;
    public ImmutableContentRef Authority { get; init; } = default!;
    public long NativeSequence { get; init; }
    public int ChangeCount { get; init; }
    [JsonPropertyName("actor")]
    public ActorReference? StoredActor { get; init; }
    [JsonIgnore]
    public ActorReference Actor => StoredActor ?? ActorReference.ForMember(ActorMemberId, ActorDisplay);
}
