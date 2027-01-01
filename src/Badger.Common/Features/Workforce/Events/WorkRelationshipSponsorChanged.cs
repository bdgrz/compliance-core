using Cntryl.Portia;
using Badger.Features.AccessControl.Models;

namespace Badger.Features.Workforce.Events;

[Discriminator("bdgrz.workforce.work-relationship.sponsor-changed", 1)]
public sealed record WorkRelationshipSponsorChanged(Uuid TenantId, Uuid RelationshipId, string WorkerIdentifier,
    long Revision, Uuid SponsorPersonId, ActorReference Actor, DateTimeOffset ChangedAt) : DomainEvent;
