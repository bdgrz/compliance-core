using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.ControlMappings.Models;

public sealed record ControlCriterionMappingReviewedChange(Uuid TenantId, Uuid ProgramId, Uuid MappingId, long Revision,
    int VersionNumber, Uuid DecisionId, string Outcome, string Rationale, Uuid ActorMemberId, string ActorDisplay,
    DateTimeOffset DecidedAt, Uuid? SeparationOfDutiesWaiverId, Uuid ControlId, Uuid EditionId,
    string CriterionIdentifier, OperationProvenance Operation)
{
    [JsonIgnore]
    public ActorReference Actor => ActorReference.ForMember(ActorMemberId, ActorDisplay);
}
