using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Work.Aggregates;
using Badger.Features.Work.Models;
using Badger.Features.Work.Readers;
using Cntryl.Portia;

namespace Badger.Features.Work.Processes;

/// <summary>Runs the one live SMTP path against a member-week owner with current source checks before each send.</summary>
sealed class WeeklyWorkDigestProcessor(IAggregateReader reader, IAggregateExecutor executor,
    IWorkDigestContentReader content, IWorkDigestDelivery delivery, WorkDigestDeliverySettings settings, TimeProvider clock)
{
    public async ValueTask ProcessMemberAsync(Uuid tenantId, Uuid userId, bool tenantActive, bool memberActive, CancellationToken ct)
    {
        if (!settings.IsReady)
            return;
        var memberId = RbacIds.Member(tenantId, userId);
        var preference = await reader.HydrateAsync(new WorkDigestPreference(tenantId, memberId), ct).ConfigureAwait(false);
        if (!WorkDigestSchedule.TryGetDue(clock.GetUtcNow(), preference.Read().TimeZoneId, out var window))
            return;
        var digest = await ReadAsync(tenantId, memberId, window.WeekOf, ct).ConfigureAwait(false);
        if (digest.RetryDeadline is null)
        {
            // A member who moved west of an already claimed week is back in the week before it; that week is not backfilled.
            var following = await ReadAsync(tenantId, memberId, window.WeekOf.AddDays(7), ct).ConfigureAwait(false);
            if (following.RetryDeadline is not null)
                return;
            await CloseAsync(tenantId, memberId, window.WeekOf.AddDays(-7), ct).ConfigureAwait(false);
            if (!await ChangeAsync(tenantId, memberId, window.WeekOf,
                    current => current.Schedule(window, settings.RetryWindow, clock.GetUtcNow()), ct).ConfigureAwait(false))
                return;
            digest = await ReadAsync(tenantId, memberId, window.WeekOf, ct).ConfigureAwait(false);
        }
        var pending = digest.Read();
        var now = clock.GetUtcNow();
        if (pending.Status == WeeklyWorkDigest.InFlight)
        {
            if (pending.LastAttemptAt is { } at && now >= at + settings.AttemptLease)
                _ = await ChangeAsync(tenantId, memberId, window.WeekOf,
                    current => current.RecordUnknown(now, "worker_interrupted"), ct).ConfigureAwait(false);
            return;
        }
        // An unknown outcome may follow an accepted message, so it ends the member-week like every other final outcome.
        if (pending.Status is not (WeeklyWorkDigest.Scheduled or WeeklyWorkDigest.RetryPending))
            return;
        if (now >= digest.RetryDeadline)
        {
            _ = await ChangeAsync(tenantId, memberId, window.WeekOf, current => current.Expire(now), ct).ConfigureAwait(false);
            return;
        }
        if (pending.NextAttemptAt is { } next && now < next || now < pending.ScheduledAt)
            return;
        if (!tenantActive || !memberActive)
        {
            _ = await ChangeAsync(tenantId, memberId, window.WeekOf,
                current => current.RecordSkipped("inactive_member", now), ct).ConfigureAwait(false);
            return;
        }
        var selected = await content.ReadAsync(tenantId, userId, pending, ct).ConfigureAwait(false);
        if (selected.Kind == WorkDigestContentReadKind.Unavailable)
            return;
        if (selected.Kind == WorkDigestContentReadKind.Skip)
        {
            _ = await ChangeAsync(tenantId, memberId, window.WeekOf,
                current => current.RecordSkipped(SkipReason(selected.SkipReason), clock.GetUtcNow()), ct).ConfigureAwait(false);
            return;
        }
        WorkDigestDispatchStatusView? claimed = null;
        if (!await ChangeAsync(tenantId, memberId, window.WeekOf, current =>
            {
                if (!current.StartAttempt(clock.GetUtcNow()))
                    return false;
                claimed = current.Read();
                return true;
            }, ct).ConfigureAwait(false) || claimed is null)
            return;
        // The claim may require a source append; recheck all business eligibility immediately before the external send.
        var final = await content.ReadAsync(tenantId, userId, claimed, ct).ConfigureAwait(false);
        if (final.Kind != WorkDigestContentReadKind.Ready)
        {
            _ = await ChangeClaimAsync(tenantId, memberId, window.WeekOf, claimed, current => final.Kind == WorkDigestContentReadKind.Skip
                ? current.RecordSkipped(SkipReason(final.SkipReason), clock.GetUtcNow())
                : current.RecordTransientRejection(clock.GetUtcNow(), settings.MaximumAttempts, settings.RetryDelay,
                    "source_unavailable_before_send"), ct).ConfigureAwait(false);
            return;
        }
        var message = final.Message ?? throw new InvalidOperationException("A ready weekly digest needs its exact current message.");
        if (message.MessageId != claimed.MessageId || message.ItemKeys is not { Count: > 0 and <= 200 })
            throw new InvalidOperationException("A weekly digest must retain its frozen message identity and bounded selected item keys.");
        WorkDigestTransportOutcome result;
        try
        {
            result = await delivery.SendAsync(tenantId, message, ct).ConfigureAwait(false);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            result = new WorkDigestTransportOutcome(WorkDigestTransportOutcomeKind.Unknown, "transport_ambiguous");
        }
        var recordedAt = clock.GetUtcNow();
        _ = await ChangeClaimAsync(tenantId, memberId, window.WeekOf, claimed, current => result.Kind switch
        {
            WorkDigestTransportOutcomeKind.Accepted => current.RecordSent(message, recordedAt),
            WorkDigestTransportOutcomeKind.DefiniteTransientRejection => current.RecordTransientRejection(recordedAt, settings.MaximumAttempts, settings.RetryDelay),
            WorkDigestTransportOutcomeKind.DefinitePermanentRejection => current.RecordPermanentRejection(recordedAt, result.FailureCode ?? "smtp_rejected"),
            _ => current.RecordUnknown(recordedAt, result.FailureCode ?? "transport_ambiguous")
        }, ct).ConfigureAwait(false);
    }

    /// <summary>Gives an earlier week that was still open when its local week ended its final outcome.</summary>
    async ValueTask CloseAsync(Uuid tenantId, Uuid memberId, DateOnly week, CancellationToken ct)
    {
        var earlier = (await ReadAsync(tenantId, memberId, week, ct).ConfigureAwait(false)).Read();
        var now = clock.GetUtcNow();
        if (earlier.Status == WeeklyWorkDigest.InFlight)
            _ = await ChangeAsync(tenantId, memberId, week,
                current => current.RecordUnknown(now, "worker_interrupted"), ct).ConfigureAwait(false);
        else if (earlier.Status is WeeklyWorkDigest.Scheduled or WeeklyWorkDigest.RetryPending)
            _ = await ChangeAsync(tenantId, memberId, week, current => current.Expire(now), ct).ConfigureAwait(false);
    }

    ValueTask<WeeklyWorkDigest> ReadAsync(Uuid tenantId, Uuid memberId, DateOnly week, CancellationToken ct) =>
        reader.HydrateAsync(new WeeklyWorkDigest(tenantId, memberId, week), ct);

    ValueTask<bool> ChangeClaimAsync(Uuid tenant, Uuid member, DateOnly week, WorkDigestDispatchStatusView claim,
        Func<WeeklyWorkDigest, bool> change, CancellationToken ct) => ChangeAsync(tenant, member, week, current =>
        {
            var actual = current.Read();
            return actual.Status == WeeklyWorkDigest.InFlight && actual.Attempts == claim.Attempts &&
                actual.LastAttemptAt == claim.LastAttemptAt && actual.MessageId == claim.MessageId && change(current);
        }, ct);

    async ValueTask<bool> ChangeAsync(Uuid tenantId, Uuid memberId, DateOnly week,
        Func<WeeklyWorkDigest, bool> change, CancellationToken ct)
    {
        try
        {
            var result = await executor.ExecuteAsync(new WeeklyWorkDigest(tenantId, memberId, week), current =>
            {
                var changed = change(current);
                var result = Result<bool>.Success(changed);
                return changed ? AggregateOutcome.Commit(result) : AggregateOutcome.Discard(result);
            }, new RequestContext<WeeklyDeliveryMutation>(new WeeklyDeliveryMutation(tenantId, memberId, week), RequestActor.System), ct).ConfigureAwait(false);
            return result.IsSuccess && result.Value;
        }
        catch (EventStreamConcurrencyException)
        {
            return false;
        }
    }

    static string SkipReason(string? source) => source switch
    {
        "empty_digest" or "empty" => "empty",
        "email_opt_out" or "email_digest_opted_out" or "opted_out" => "opted_out",
        "no_verified_email" or "verified_email_unavailable" => "no_verified_email",
        _ => "inactive_member"
    };

    sealed record WeeklyDeliveryMutation(Uuid TenantId, Uuid MemberId, DateOnly WeekOf) : IRequest;
}
