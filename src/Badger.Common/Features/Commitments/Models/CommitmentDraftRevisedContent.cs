using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.Commitments.Contracts;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Commitments.Models;

public sealed record CommitmentDraftRevisedContent(Uuid TenantId, Uuid ProgramId, Uuid DraftId,
    long Revision, string Statement, string Context, string SourceReference,
    Uuid ActorMemberId, string ActorDisplay, DateTimeOffset ChangedAt) : ICommitmentMutationContent
{
    [JsonPropertyName("actor")]
    public ActorReference? StoredActor { get; init; }

    [JsonIgnore]
    public ActorReference Actor => StoredActor ?? ActorReference.ForMember(ActorMemberId, ActorDisplay);
}
