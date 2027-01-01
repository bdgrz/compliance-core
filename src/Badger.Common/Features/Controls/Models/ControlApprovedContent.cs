using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
namespace Badger.Features.Controls.Models;

/// <summary>Activates an immutable control version from one exact reviewed draft revision.</summary>
public sealed record ControlApprovedContent(Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    Uuid VersionId, long Revision, Uuid ApprovalDecisionId, Uuid AcceptedReviewDecisionId,
    ControlDraftContent Content, Uuid OwnerAssignmentId, Uuid OwnerMemberId,
    Uuid ActorMemberId, string ActorDisplay, string Rationale, DateOnly EffectiveFrom,
    DateTimeOffset DecidedAt, Uuid? SeparationOfDutiesWaiverId = null,
    Uuid? PredecessorVersionId = null, string? ImpactDigest = null,
    Uuid? OwnerPersonId = null) : IControlMutationContent
{
    [JsonPropertyName("actor")]
    public ActorReference? StoredActor { get; init; }

    [JsonIgnore]
    public ActorReference Actor => StoredActor ?? ActorReference.ForMember(
        ActorMemberId, ActorDisplay);
}
