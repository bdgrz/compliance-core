using Cntryl.Portia;
using Badger.Features.AccessControl.Models;

namespace Badger.Features.Workforce.Events;

[Discriminator("bdgrz.workforce.work-relationship.started", 1)]
public sealed record WorkRelationshipStarted(Uuid TenantId, Uuid RelationshipId, string WorkerIdentifier,
    long Revision, DateOnly StartDate, ActorReference Actor, DateTimeOffset ChangedAt) : DomainEvent;
