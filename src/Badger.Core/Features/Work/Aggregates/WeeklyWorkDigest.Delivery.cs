using Badger.Features.Work.Events;
using Badger.Features.Work.History;
using Badger.Features.Work.Models;
using Badger.Features.Work.Rules;
using Cntryl.Portia;

namespace Badger.Features.Work.Aggregates;

public sealed partial class WeeklyWorkDigest
{
    readonly Uuid _deliveryMember;
    readonly DateOnly _deliveryWeek;
    WorkDigestDispatchState? _deliveryState;
    public bool DeliveryMode => _deliveryMember != Uuid.Empty;
    public WeeklyWorkDigestSent? SentResult { get; private set; }
    public WeeklyWorkDigestSkipped? SkippedResult { get; private set; }

    public static WeeklyWorkDigest ForDelivery(Uuid tenantId, Uuid memberId, DateOnly weekOf)
    {
        if (tenantId == Uuid.Empty || memberId == Uuid.Empty || weekOf == default || weekOf.DayOfWeek != DayOfWeek.Monday)
            throw new ArgumentException("A weekly delivery needs its tenant, member and Monday identity.");
        return new WeeklyWorkDigest(tenantId, IdFor(tenantId, memberId, weekOf), deliveryMember: memberId, deliveryWeek: weekOf);
    }

    internal WorkDigestDispatchStatusView ReadDelivery() => (_deliveryState?.View(TenantId, _deliveryMember) ??
        new WorkDigestDispatchStatusView(TenantId, _deliveryMember, _deliveryWeek, "UTC", DateTimeOffset.MinValue,
            "not_scheduled", 0, null, Uuid.Empty, DateTimeOffset.MinValue, null, null, null, null, null)) with
    { Revision = checked((long)Version) };

    internal bool ScheduleDelivery(WorkDigestScheduleWindow window, TimeSpan retryWindow, DateTimeOffset at)
    {
        if (!DeliveryMode || _deliveryState is not null || window.WeekOf != _deliveryWeek || at < window.ScheduledAt ||
            !WorkDigestSchedule.IsCurrentWeek(window.WeekOf, window.TimeZoneId, at))
            return false;
        var rules = new WorkDigestDispatchRules(TenantId, _deliveryMember);
        if (!rules.Schedule(window, Uuid.CreateVersion5(Id, "message"), retryWindow, at))
            return false;
        RaiseEvent(rules.PendingEvents.Single());
        return true;
    }

    internal bool StartDeliveryAttempt(DateTimeOffset at) => ChangeDelivery(rules => rules.StartAttempt(_deliveryWeek, at));
    internal bool RecordDeliveryUnknown(DateTimeOffset at, string reason) => ChangeDelivery(rules => rules.RecordUnknown(_deliveryWeek, at, reason));
    internal bool RecoverInterruptedDelivery(DateTimeOffset at) => ChangeDelivery(rules => rules.RecordInterruptedAttempt(_deliveryWeek, at));
    internal bool RetryRejectedDelivery(DateTimeOffset at, int maximumAttempts, TimeSpan delay,
        string reason = "transient_rejection") =>
        ChangeDelivery(rules => rules.RecordTransientRejection(_deliveryWeek, at, maximumAttempts, delay, reason));
    internal bool RecordRejectedDelivery(DateTimeOffset at, string reason) =>
        ChangeDelivery(rules => rules.RecordPermanentRejection(_deliveryWeek, at, reason));
    internal bool ExpireDelivery(DateTimeOffset at) => ChangeDelivery(rules => rules.RecordRetryWindowExpired(_deliveryWeek, at));

    bool ChangeDelivery(Func<WorkDigestDispatchRules, bool> change)
    {
        if (!DeliveryMode || _deliveryState is null || SentResult is not null || SkippedResult is not null)
            return false;
        var rules = new WorkDigestDispatchRules(TenantId, _deliveryMember);
        rules.Restore(_deliveryState);
        if (!change(rules))
            return false;
        RaiseEvent(rules.PendingEvents.Single());
        return true;
    }

    internal bool RecordWeeklySent(WorkDigestDeliveryMessage message, DateTimeOffset at)
    {
        if (_deliveryState is not { Status: WorkDigestDispatch.InFlight } state || SentResult is not null || SkippedResult is not null ||
            message.MessageId != state.MessageId || message.ItemKeys is not { Count: > 0 and <= 200 } keys ||
            keys.Any(key => key == Uuid.Empty) || keys.Distinct().Count() != keys.Count ||
            string.IsNullOrWhiteSpace(message.Recipient) || message.Recipient.Length > 320 || message.Recipient.Any(char.IsControl) ||
            at < state.LastUpdatedAt)
            return false;
        RaiseEvent(new WeeklyWorkDigestSent(TenantId, _deliveryMember, _deliveryWeek, state.TimeZoneId,
            state.MessageId, keys.ToArray(), message.Recipient, at));
        return true;
    }

    internal bool RecordWeeklySkipped(string reason, DateTimeOffset at)
    {
        if (_deliveryState is not { } state || SentResult is not null || SkippedResult is not null ||
            state.Status is not (WorkDigestDispatch.Scheduled or WorkDigestDispatch.RetryPending or WorkDigestDispatch.InFlight) ||
            reason is not ("empty" or "opted_out" or "no_verified_email" or "inactive_member") || at < state.LastUpdatedAt)
            return false;
        RaiseEvent(new WeeklyWorkDigestSkipped(TenantId, _deliveryMember, _deliveryWeek, state.TimeZoneId, reason, at));
        return true;
    }

    void ApplyDeliveryTechnical(DomainEvent fact)
    {
        var (_, _, week) = WorkDigestDispatchHistory.Scope(fact);
        var rules = new WorkDigestDispatchRules(TenantId, _deliveryMember);
        if (_deliveryState is { } state)
            rules.Restore(state);
        rules.Replay(fact);
        _deliveryState = rules.States[week];
    }

    void ApplyWeeklySent(WeeklyWorkDigestSent fact)
    {
        var state = _deliveryState!;
        SentResult = fact;
        _deliveryState = state with { Status = WorkDigestDispatch.Sent, LastUpdatedAt = fact.SentAt, FailureCode = null, NextAttemptAt = null };
    }

    void ApplyWeeklySkipped(WeeklyWorkDigestSkipped fact)
    {
        var state = _deliveryState!;
        SkippedResult = fact;
        _deliveryState = state with { Status = WorkDigestDispatch.Skipped, LastUpdatedAt = fact.SkippedAt, FailureCode = fact.Reason, NextAttemptAt = null };
    }
}
