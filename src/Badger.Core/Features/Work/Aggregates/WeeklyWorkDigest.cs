using Badger.Features.Work.Events;
using Badger.Features.Work.Models;
using Cntryl.Portia;

namespace Badger.Features.Work.Aggregates;

/// <summary>
///     One weekly digest for one member and week. It is scheduled once and ends as sent, skipped, rejected, expired or
///     unknown. An unknown outcome may follow an accepted message, so it ends the member-week like every other outcome: the
///     digest is never sent again. Only an attempt known not to have been accepted can be retried, inside the retry window.
/// </summary>
public sealed class WeeklyWorkDigest : Aggregate
{
    public const string Area = "weekly-work-digests";
    public const string NotScheduled = "not_scheduled";
    public const string Scheduled = "scheduled";
    public const string InFlight = "in_flight";
    public const string RetryPending = "retry_pending";
    public const string Sent = "sent";
    public const string Skipped = "skipped";
    public const string PermanentFailure = "permanent_failure";
    public const string RetryExhausted = "retry_exhausted";
    public const string Unknown = "unknown";

    WorkDigestDispatchState? _state;

    public WeeklyWorkDigest(Uuid tenantId, Uuid memberId, DateOnly weekOf)
        : base(IdFor(tenantId, memberId, weekOf), new EventStreamAddress(tenantId.ToString(), Area,
            IdFor(tenantId, memberId, weekOf).ToString()))
    {
        (TenantId, MemberId, WeekOf) = (tenantId, memberId, weekOf);
        On<WorkDigestDispatchScheduled>(ev => _state = new WorkDigestDispatchState(ev.WeekOf, ev.TimeZoneId,
            ev.ScheduledAt, ev.RetryDeadline, ev.MessageId, Scheduled, 0, null, ev.RecordedAt, null, null));
        On<WorkDigestDispatchAttemptStarted>(ev => _state = _state! with
        {
            Status = InFlight,
            Attempts = ev.Attempt,
            LastAttemptAt = ev.StartedAt,
            LastUpdatedAt = ev.StartedAt,
            NextAttemptAt = null,
        });
        On<WorkDigestDispatchOutcomeRecorded>(ev => _state = _state! with
        {
            Status = ev.Status,
            LastUpdatedAt = ev.RecordedAt,
            NextAttemptAt = ev.NextAttemptAt,
            FailureCode = ev.FailureCode,
        });
        On<WeeklyWorkDigestSent>(ev => _state = _state! with
        {
            Status = Sent,
            LastUpdatedAt = ev.SentAt,
            NextAttemptAt = null,
            FailureCode = null,
        });
        On<WeeklyWorkDigestSkipped>(ev => _state = _state! with
        {
            Status = Skipped,
            LastUpdatedAt = ev.SkippedAt,
            NextAttemptAt = null,
            FailureCode = ev.Reason,
        });
    }

    public Uuid TenantId { get; }
    public Uuid MemberId { get; }
    public DateOnly WeekOf { get; }

    /// <summary>When the last attempt must have started, or null before the digest is scheduled.</summary>
    public DateTimeOffset? RetryDeadline => _state?.RetryDeadline;

    public static bool IsWeek(DateOnly weekOf) => weekOf != default && weekOf.DayOfWeek == DayOfWeek.Monday;

    public static Uuid IdFor(Uuid tenantId, Uuid memberId, DateOnly weekOf) =>
        tenantId == Uuid.Empty || memberId == Uuid.Empty || !IsWeek(weekOf)
            ? throw new ArgumentException("A weekly digest needs its tenant, member and Monday.")
            : Uuid.CreateVersion5(tenantId, string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $"weekly-work-digest:{memberId}:{weekOf:yyyy-MM-dd}"));

    /// <summary>Current redacted state; <see cref="NotScheduled" /> until this week is claimed.</summary>
    public WorkDigestDispatchStatusView Read() => (_state?.View(TenantId, MemberId) ??
        new WorkDigestDispatchStatusView(TenantId, MemberId, WeekOf, "UTC", DateTimeOffset.MinValue, NotScheduled, 0,
            null, Uuid.Empty, DateTimeOffset.MinValue, null, null)) with
    { Revision = checked((long)Version) };

    /// <summary>Claims this member's week once and freezes its time zone, message identity and retry deadline.</summary>
    internal bool Schedule(WorkDigestScheduleWindow window, TimeSpan retryWindow, DateTimeOffset at)
    {
        if (_state is not null || window.WeekOf != WeekOf || retryWindow <= TimeSpan.Zero || at < window.ScheduledAt ||
            !WorkDigestSchedule.IsCurrentWeek(window.WeekOf, window.TimeZoneId, at))
            return false;
        var deadline = window.ScheduledAt + retryWindow;
        var nextWeek = WorkDigestSchedule.NextWeekStartUtc(WeekOf, window.TimeZoneId);
        RaiseEvent(new WorkDigestDispatchScheduled(TenantId, MemberId, WeekOf,
            WorkDigestSchedule.NormalizeTimeZoneId(window.TimeZoneId), window.ScheduledAt,
            Uuid.CreateVersion5(Id, "message"), nextWeek < deadline ? nextWeek : deadline, at));
        return true;
    }

    public bool StartAttempt(DateTimeOffset at)
    {
        if (_state is not { } state || at < state.ScheduledAt || at >= state.RetryDeadline ||
            state.Status != Scheduled && (state.Status != RetryPending || state.NextAttemptAt is not { } next || at < next))
            return false;
        RaiseEvent(new WorkDigestDispatchAttemptStarted(TenantId, MemberId, WeekOf, state.Attempts + 1, at));
        return true;
    }

    internal bool RecordSent(WorkDigestDeliveryMessage message, DateTimeOffset at)
    {
        if (_state is not { Status: InFlight } state || message.MessageId != state.MessageId ||
            message.ItemKeys is not { Count: > 0 and <= 200 } keys ||
            keys.Any(static key => key == Uuid.Empty) || keys.Distinct().Count() != keys.Count ||
            string.IsNullOrWhiteSpace(message.Recipient) || message.Recipient.Length > 320 ||
            message.Recipient.Any(char.IsControl) || at < state.LastUpdatedAt)
            return false;
        RaiseEvent(new WeeklyWorkDigestSent(TenantId, MemberId, WeekOf, state.TimeZoneId, state.MessageId,
            keys.ToArray(), message.Recipient, at));
        return true;
    }

    /// <summary>Ends the week without a message: the digest is empty or the member may not receive it.</summary>
    public bool RecordSkipped(string reason, DateTimeOffset at)
    {
        if (_state is not { Status: Scheduled or RetryPending or InFlight } state ||
            reason is not ("empty" or "opted_out" or "no_verified_email" or "inactive_member") || at < state.LastUpdatedAt)
            return false;
        RaiseEvent(new WeeklyWorkDigestSkipped(TenantId, MemberId, WeekOf, state.TimeZoneId, reason, at));
        return true;
    }

    /// <summary>The provider may have accepted the message, so this week is never attempted again.</summary>
    public bool RecordUnknown(DateTimeOffset at, string reason) => EndAttempt(Unknown, at, null, reason);

    public bool RecordPermanentRejection(DateTimeOffset at, string reason) =>
        EndAttempt(PermanentFailure, at, null, reason);

    /// <summary>The provider did not accept the message; retry later unless the attempts or the window are used up.</summary>
    public bool RecordTransientRejection(DateTimeOffset at, int maximumAttempts, TimeSpan retryDelay,
        string reason = "transient_rejection") =>
        _state is { } state && (state.Attempts >= maximumAttempts || at + retryDelay >= state.RetryDeadline
            ? EndAttempt(RetryExhausted, at, null, reason)
            : EndAttempt(RetryPending, at, at + retryDelay, reason));

    /// <summary>Ends a digest whose retry window, never longer than its local week, closed before it was attempted again.</summary>
    public bool Expire(DateTimeOffset at)
    {
        if (_state is not { Status: Scheduled or RetryPending } state || at < state.RetryDeadline)
            return false;
        RaiseEvent(new WorkDigestDispatchOutcomeRecorded(TenantId, MemberId, WeekOf, RetryExhausted, at, null,
            "retry_window_expired"));
        return true;
    }

    bool EndAttempt(string status, DateTimeOffset at, DateTimeOffset? nextAttemptAt, string reason)
    {
        if (_state is not { Status: InFlight })
            return false;
        RaiseEvent(new WorkDigestDispatchOutcomeRecorded(TenantId, MemberId, WeekOf, status, at, nextAttemptAt, reason));
        return true;
    }
}
