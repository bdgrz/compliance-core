using Cntryl.Portia;
using Badger.Features.ControlMappings.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.ControlMappings.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.ControlMappings.Events;

[Discriminator("bdgrz.criterion_applicability.not_applicable_proposed", 3)]
public sealed record CriterionNotApplicableProposed(Uuid TenantId, Uuid ProgramId, Uuid DecisionId, long Revision,
    int VersionNumber, Uuid EditionId, string CriterionIdentifier, Uuid ProposerMemberId,
    ActorReference Actor, DateTimeOffset ProposedAt, ImmutableContentRef Content, MappingLineHeader Header, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, IMappingLineFact;
