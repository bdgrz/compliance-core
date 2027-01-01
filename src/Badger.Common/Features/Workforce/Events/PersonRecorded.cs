using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Events;

[Discriminator("bdgrz.workforce.person.recorded", 1)]
public sealed record PersonRecorded(Uuid TenantId, Uuid PersonId, string DisplayName,
    string? WorkEmail, ActorReference Actor, DateTimeOffset ChangedAt,
    PersonalContactDetails? PersonalContact = null) : DomainEvent;
