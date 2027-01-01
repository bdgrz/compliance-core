using Badger.Features.AccessControl.Models;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Events;

[Discriminator("bdgrz.criteria.criteria-edition-draft-request-cancelled", 1)]
public sealed record CriteriaEditionDraftRequestCancelled(Uuid EditionId, Uuid OperationId, long ExecutionGeneration, Uuid TargetOperationId, ActorAttribution Actor, AccessAdmissionEvidence Admission) : DomainEvent;
