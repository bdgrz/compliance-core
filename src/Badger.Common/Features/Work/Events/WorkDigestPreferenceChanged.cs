using Cntryl.Portia;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Models;
using Badger.Features.Work.Commands;
namespace Badger.Features.Work.Events;

[Discriminator("bdgrz.work.digest_preference.changed", 1)]
public sealed record WorkDigestPreferenceChanged(Uuid TenantId, Uuid MemberId,
    bool EmailDigestEnabled, ActorReference ChangedBy, DateTimeOffset ChangedAt) : DomainEvent
{
    /// <summary>Validated member time zone; older persisted events default to UTC.</summary>
    public string TimeZoneId { get; init; } = "UTC";
}
