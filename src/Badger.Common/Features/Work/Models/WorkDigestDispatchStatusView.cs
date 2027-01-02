using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Work.Models;

/// <summary>Redacted delivery state for one tenant member's weekly digest.</summary>
public sealed record WorkDigestDispatchStatusView(Uuid TenantId, Uuid MemberId,
    DateOnly WeekOf, string TimeZoneId, DateTimeOffset ScheduledAt, string Status,
    int Attempts, DateTimeOffset? LastAttemptAt, Uuid MessageId,
    DateTimeOffset LastUpdatedAt, DateTimeOffset? NextAttemptAt, string? FailureCode)
{
    /// <summary>Revision of this member-week digest at this read; zero when it was never scheduled.</summary>
    public long Revision { get; init; }
}
