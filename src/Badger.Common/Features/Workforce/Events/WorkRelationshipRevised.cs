using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Work.Commands;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Events;

[Discriminator("bdgrz.workforce.work-relationship.revised", 1)]
public sealed record WorkRelationshipRevised(Uuid TenantId, Uuid RelationshipId, long Revision,
    WorkRelationshipTerms Terms, ActorReference Actor, DateTimeOffset ChangedAt) : DomainEvent;
