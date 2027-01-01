using Cntryl.Portia;
using Badger.Features.Proofs.Models;
using Badger.Features.Work.Models;

namespace Badger.Features.Work.Services;

/// <summary>Durable, insert-once technical page admission and completion.</summary>
public interface IWeeklyDigestSchedulePages
{
    Task<WeeklyDigestSchedulePage?> ReadAsync(Uuid tenantId, Uuid pageId, CancellationToken ct);
    Task<Result<WeeklyDigestSchedulePage>> AcceptIfAbsentAsync(WeeklyDigestSchedulePage candidate,
        CancellationToken ct);
    Task<WeeklyDigestSchedulePage> CompleteAsync(WeeklyDigestSchedulePage admitted,
        ImmutableContentRef result, CancellationToken ct);
}
