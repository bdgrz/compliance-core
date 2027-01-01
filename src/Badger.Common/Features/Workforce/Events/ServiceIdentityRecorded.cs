using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Events;

[Discriminator("bdgrz.workforce.service-identity.recorded", 1)]
public sealed record ServiceIdentityRecorded(Uuid TenantId, Uuid ServiceIdentityId,
    ServiceIdentityTerms Terms, ActorReference Actor, DateTimeOffset ChangedAt) : DomainEvent;
