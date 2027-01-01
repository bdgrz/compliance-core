using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Events;

[Discriminator("bdgrz.workforce.person.revised", 1)]
public sealed record PersonRevised(Uuid TenantId, Uuid PersonId, long Revision,
    string DisplayName, string? WorkEmail, ActorReference Actor, DateTimeOffset ChangedAt,
    PersonalContactDetails? PersonalContact = null)
    : DomainEvent;
