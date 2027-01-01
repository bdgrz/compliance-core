using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Applications.Events;

[Discriminator("bdgrz.application.relationship.removed", 1)]
public sealed record ApplicationRelationshipRemoved(Uuid TenantId, Uuid ApplicationId,
    Uuid RelationshipId, long RelationshipRevision, Uuid TargetApplicationId,
    string RelationshipType, Uuid ActorMemberId, string ActorDisplay,
    DateTimeOffset ChangedAt) : DomainEvent, INativeOperationFact
{
    public OperationProvenance Operation { get; init; } = null!;
    public ImmutableContentRef? FirstResponse { get; init; }
    public ImmutableContentRef? OperationResult { get; init; }

    /// <summary>Reason recorded by the governed relationship removal contract, when present.</summary>
    public string? Reason { get; init; }

    [JsonPropertyName("actor")]
    public ActorReference? StoredActor { get; init; }

    [JsonIgnore]
    public ActorReference Actor => StoredActor ?? ActorReference.ForMember(
        ActorMemberId, ActorDisplay);
}
