using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Controls.Contracts;
namespace Badger.Features.Controls.Models;

public sealed record ControlDraftCreatedContent(Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    Uuid CreateRequestId, string Identifier, ControlDraftContent Content, Uuid ActorMemberId,
    string ActorDisplay, DateTimeOffset ChangedAt) : IControlMutationContent
{
    [JsonPropertyName("actor")]
    public ActorReference? StoredActor { get; init; }

    [JsonIgnore]
    public ActorReference Actor => StoredActor ?? ActorReference.ForMember(ActorMemberId, ActorDisplay);
}
