using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.ControlMappings.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.ControlMappings.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.ControlMappings.Events;

[Discriminator("bdgrz.control_mapping.proposed", 3)]
public sealed record ControlCriterionMappingProposed(Uuid TenantId, Uuid ProgramId, Uuid MappingId, long Revision,
    int VersionNumber, Uuid ControlId, Uuid ControlVersionId, Uuid EditionId, string CriterionIdentifier,
    string CriterionKind, Uuid ActorMemberId, string ActorDisplay,
    DateTimeOffset ProposedAt, ImmutableContentRef Content, MappingLineHeader Header, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, IMappingLineFact
{
    [JsonIgnore]
    public ActorReference Actor => ActorReference.ForMember(ActorMemberId, ActorDisplay);
}
