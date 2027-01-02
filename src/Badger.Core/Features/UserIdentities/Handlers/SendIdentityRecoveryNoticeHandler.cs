using Cntryl.Portia;
using Badger.Features.Processes.Models;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Commands;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.UserIdentities.Services;
namespace Badger.Features.UserIdentities.Handlers;

/// <summary>
///     Sends the completion notice to the verified address under the at-least-once notice policy. The swap is already
///     durable, so a failing delivery never changes the completed recovery. Every attempt is opened in the delivery
///     ledger before the relay is called and uses the same bounded budget as a challenge. A delivered notice is never
///     sent again. A permanent rejection or a spent budget is a permanent failure of this receiver, which quarantines
///     its process record for an operator instead of retrying forever.
/// </summary>
public sealed class SendIdentityRecoveryNoticeHandler(IdentityRecoveryReceiverSupport support,
    IEmailChallengeDelivery delivery, IEmailChallengeDeliveryLedger ledger, TimeProvider clock)
    : IRequestHandler<SendIdentityRecoveryNotice, ReceiverOutcome>
{
    /// <summary>The ledger purpose of a completion notice.</summary>
    public const string Purpose = "identity_recovery_notice";

    /// <summary>The ledger identity of a recovery's notice, which is separate from the delivery of its challenge.</summary>
    public static Uuid DeliveryId(Uuid challengeId) => Uuid.CreateVersion5(challengeId, "identity-recovery-notice");

    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<SendIdentityRecoveryNotice> context,
        CancellationToken ct)
    {
        var request = context.Request;
        var verified = await support.VerifyRecoveryFactAsync(request.Source, request, ct).ConfigureAwait(false);
        if (!verified.IsSuccess)
            return Result<ReceiverOutcome>.Failure(verified.Error!);
        var intent = await support.ReadIntentAsync(request, ct).ConfigureAwait(false);
        if (!intent.IsSuccess)
            return Result<ReceiverOutcome>.Failure(intent.Error!);
        if (request.Target != IdentityRecoveryReceiverSupport.NoticeStream(request.ChallengeId) ||
            !EmailAddresses.TryNormalize(request.Recipient, out var recipient))
            return IdentityRecoveryReceiverSupport.Invalid<ReceiverOutcome>(
                "The command does not name this recovery's notice and a valid recipient.");

        var address = await support.Reader.HydrateAsync(new EmailAddress(recipient, Uuid.Empty, null, request.ChallengeId), ct).ConfigureAwait(false);
        if (address.ClaimOf(request.ChallengeId) is not { } claim || claim.Fact.UserId != intent.Value!.AccountId)
            return IdentityRecoveryReceiverSupport.Invalid<ReceiverOutcome>(
                "The recipient is not the address that claimed this recovery.");
        if (!address.IsRecoveryChallengeCompleted(request.ChallengeId))
            return IdentityRecoveryReceiverSupport.Wait("The original challenge is not completed yet.");

        return await DeliverAsync(request, claim.Fact.UserId, recipient, ct).ConfigureAwait(false);
    }

    async ValueTask<Result<ReceiverOutcome>> DeliverAsync(SendIdentityRecoveryNotice request, Uuid userId,
        string recipient, CancellationToken ct)
    {
        var deliveryId = DeliveryId(request.ChallengeId);
        var record = await ledger.ReadAsync(deliveryId, ct).ConfigureAwait(false);
        if (record is { HasOpenAttempt: true, Latest: { } interrupted })
            // A previous run stopped between the relay call and its outcome, so that outcome is unknown.
            _ = await ledger.RecordOutcomeAsync(deliveryId, interrupted.AttemptId,
                EmailChallengeFailureCertainty.Unknown, "outcome_not_recorded", request.CommandId,
                clock.GetUtcNow(), ct).ConfigureAwait(false);

        record = await ledger.OpenAttemptAsync(deliveryId, Purpose, clock.GetUtcNow(), ct).ConfigureAwait(false);
        if (record.Latest is not { IsOpen: true } attempt)
            return record.IsDelivered ? Sent() : Undeliverable();

        try
        {
            await delivery.SendRecoveryCompletedAsync(request.ChallengeId, userId, recipient, ct)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            var failure = exception as EmailChallengeDeliveryException ?? new EmailChallengeDeliveryException(
                EmailChallengeFailureCertainty.Unknown, "transport_ambiguous");
            var failed = await ledger.RecordOutcomeAsync(deliveryId, attempt.AttemptId, failure.Certainty,
                failure.FailureCode, request.CommandId, clock.GetUtcNow(), ct).ConfigureAwait(false);
            return failed.Record.IsFailed
                ? Undeliverable()
                : IdentityRecoveryReceiverSupport.Wait("Identity recovery notice delivery failed.");
        }

        _ = await ledger.RecordOutcomeAsync(deliveryId, attempt.AttemptId, EmailChallengeDeliveryAttempt.Sent, null,
            request.CommandId, clock.GetUtcNow(), ct).ConfigureAwait(false);
        return Sent();
    }

    static Result<ReceiverOutcome> Sent() =>
        Result<ReceiverOutcome>.Success(new ReceiverOutcome.Performed("recovery notice sent"));

    static Result<ReceiverOutcome> Undeliverable() => IdentityRecoveryReceiverSupport.Invalid<ReceiverOutcome>(
        "The identity recovery notice could not be delivered and needs an operator.");
}
