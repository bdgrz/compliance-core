using Cntryl.Portia;
using Badger.Features.Work.Commands;
namespace Badger.Features.Work.Events;

[Discriminator("bdgrz.work.digest_dispatch.attempt_started", 1)]
public sealed record WorkDigestDispatchAttemptStarted(Uuid TenantId, Uuid MemberId,
    DateOnly WeekOf, int Attempt, DateTimeOffset StartedAt) : DomainEvent;
