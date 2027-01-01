using Cntryl.Portia;
using Badger.Features.Work.Models;
namespace Badger.Features.Work.Commands;

/// <summary>Records the schedule weekly work digest intent required by the owning feature workflow.</summary>
[Discriminator("bdgrz.work.schedule-weekly-work-digest", 2)]
public sealed record ScheduleWeeklyWorkDigest(Uuid TenantId, DateOnly WeekStarting, string ScheduleKey,
    int Limit = 50, string? Cursor = null) : IRequest<WorkDigestSchedulePageView>;
