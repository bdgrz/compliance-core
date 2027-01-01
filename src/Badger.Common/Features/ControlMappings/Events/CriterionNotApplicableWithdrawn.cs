using Cntryl.Portia;
using Badger.Features.ControlMappings.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.ControlMappings.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.ControlMappings.Events;

[Discriminator("bdgrz.criterion_applicability.not_applicable_withdrawn", 3)]
public sealed record CriterionNotApplicableWithdrawn(Uuid TenantId, Uuid ProgramId, Uuid DecisionId, long Revision,
    int VersionNumber, ActorReference Actor, DateTimeOffset WithdrawnAt, Uuid EditionId,
    string CriterionIdentifier, ImmutableContentRef Content, MappingLineHeader Header, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, IMappingLineFact;
