using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Applications.Events;

[Discriminator("bdgrz.application.relationship.approved", 1)]
public sealed record ApplicationRelationshipApproved(Uuid TenantId, Uuid RelationshipId,
    Uuid SourceApplicationId, Uuid TargetApplicationId, long Revision,
    long SourceApplicationRevision, long TargetApplicationRevision, string ImpactDigest,
    Uuid ApproverMemberId, string ApproverDisplay, DateTimeOffset ApprovedAt) : DomainEvent,
    INativeOperationFact
{
    public OperationProvenance Operation { get; init; } = null!;
    public ImmutableContentRef? FirstResponse { get; init; }
    public ImmutableContentRef? OperationResult { get; init; }

    [JsonPropertyName("approver")]
    public ActorReference? StoredApprover { get; init; }

    [JsonIgnore]
    public ActorReference Approver => StoredApprover ??
        ActorReference.ForMember(ApproverMemberId, ApproverDisplay);
}
