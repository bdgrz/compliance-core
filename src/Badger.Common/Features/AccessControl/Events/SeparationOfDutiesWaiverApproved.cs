using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Events;

[Discriminator("bdgrz.sod-waiver.approved", 1)]
public sealed record SeparationOfDutiesWaiverApproved(
    Uuid TenantId,
    Uuid WaiverId,
    Uuid ApproverMemberId,
    string ApproverDisplay,
    DateTimeOffset ApprovedAt) : DomainEvent
{
    [JsonPropertyName("actor")]
    public ActorReference? StoredActor { get; init; }

    [JsonIgnore]
    public ActorReference Actor => StoredActor ?? ActorReference.ForMember(
        ApproverMemberId, ApproverDisplay);
}
