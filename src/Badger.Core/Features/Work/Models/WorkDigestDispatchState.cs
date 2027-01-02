using Cntryl.Portia;
namespace Badger.Features.Work.Models;

sealed record WorkDigestDispatchState(DateOnly WeekOf, string TimeZoneId, DateTimeOffset ScheduledAt,
    DateTimeOffset RetryDeadline, Uuid MessageId, string Status, int Attempts,
    DateTimeOffset? LastAttemptAt, DateTimeOffset LastUpdatedAt, DateTimeOffset? NextAttemptAt,
    string? FailureCode)
{
    public WorkDigestDispatchStatusView View(Uuid tenantId, Uuid memberId) =>
        new(tenantId, memberId, WeekOf, TimeZoneId, ScheduledAt, Status, Attempts,
            LastAttemptAt, MessageId, LastUpdatedAt, NextAttemptAt, FailureCode);
}
