using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Work.Commands;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Events;

[Discriminator("bdgrz.workforce.work-relationship.recorded", 1)]
public sealed record WorkRelationshipRecorded(Uuid TenantId, Uuid RelationshipId, Uuid PersonId,
    string SourceWorkerId, WorkRelationshipTerms Terms, ActorReference Actor,
    DateTimeOffset ChangedAt, WorkforceSourceIdentity? Source = null) : DomainEvent;
