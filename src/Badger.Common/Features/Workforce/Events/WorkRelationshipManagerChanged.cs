using Cntryl.Portia;
using Badger.Features.AccessControl.Models;

namespace Badger.Features.Workforce.Events;

[Discriminator("bdgrz.workforce.work-relationship.manager-changed", 1)]
public sealed record WorkRelationshipManagerChanged(Uuid TenantId, Uuid RelationshipId, string WorkerIdentifier,
    long Revision, Uuid? ManagerPersonId, ActorReference Actor, DateTimeOffset ChangedAt) : DomainEvent;
