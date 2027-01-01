using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Work.Commands;
namespace Badger.Features.Work.Events;

/// <summary>Schedules one member's stable weekly digest identity for delivery processing.</summary>
[Discriminator("bdgrz.work.weekly-digest.scheduled", 1)]
public sealed record WeeklyWorkDigestScheduled(
    Uuid TenantId,
    Uuid DigestId,
    Uuid MemberId,
    DateOnly WeekStarting,
    string ScheduleKey,
    ActorReference ScheduledBy,
    DateTimeOffset ScheduledAt) : DomainEvent;
