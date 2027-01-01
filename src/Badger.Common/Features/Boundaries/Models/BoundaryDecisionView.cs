using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.Boundaries.Models;

public sealed record BoundaryDecisionView(Uuid TenantId, Uuid BoundaryId,
    Uuid DecisionId, Uuid VersionId, long Revision, string Outcome,
    Uuid ActorMemberId, string ActorDisplay, string Rationale,
    DateTimeOffset DecidedAt, Uuid? SupersedesDecisionId,
    Uuid? ReliesOnDecisionId, string? ImpactDigest,
    Uuid? SeparationOfDutiesWaiverId = null)
{
    readonly ActorReference? _actor;

    /// <summary>The recorded decision actor, with a legacy projection fallback.</summary>
    [JsonPropertyName("actor")]
    public ActorReference Actor
    {
        get => _actor ?? ActorReference.ForMember(ActorMemberId, ActorDisplay);
        init => _actor = value;
    }

    /// <summary>Whether this decision used an approved separation-of-duties waiver.</summary>
    [JsonPropertyName("separation_of_duties_waived")]
    public bool SeparationOfDutiesWaived => SeparationOfDutiesWaiverId is not null;
}
