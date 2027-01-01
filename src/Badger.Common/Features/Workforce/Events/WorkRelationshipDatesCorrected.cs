using Cntryl.Portia;
using Badger.Features.AccessControl.Models;

namespace Badger.Features.Workforce.Events;

[Discriminator("bdgrz.workforce.work-relationship.dates-corrected", 1)]
public sealed record WorkRelationshipDatesCorrected(Uuid TenantId, Uuid RelationshipId, string WorkerIdentifier,
    long Revision, DateOnly StartDate, DateOnly? EndDate, string Reason, ActorReference Actor, DateTimeOffset ChangedAt) : DomainEvent;
