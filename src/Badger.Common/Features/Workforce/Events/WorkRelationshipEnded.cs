using Cntryl.Portia;
using Badger.Features.AccessControl.Models;

namespace Badger.Features.Workforce.Events;

[Discriminator("bdgrz.workforce.work-relationship.ended", 1)]
public sealed record WorkRelationshipEnded(Uuid TenantId, Uuid RelationshipId, string WorkerIdentifier,
    long Revision, DateOnly EndDate, string? Reason, ActorReference Actor, DateTimeOffset ChangedAt) : DomainEvent;
