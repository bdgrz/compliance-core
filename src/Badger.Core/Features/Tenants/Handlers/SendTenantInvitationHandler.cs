using System.Security.Cryptography;
using System.Text;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Commands;
using Badger.Features.Tenants.Events;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.Content.Persistence;
namespace Badger.Features.Tenants.Handlers;

/// <summary>
///     Performs the external send of the delivery process for one frozen payload. The attempt is begun and stored
///     before the send with a stable identity, and the provider result is stored on that attempt afterwards. A replay
///     that finds an open attempt records an unknown outcome instead of resending, because the provider may have
///     accepted the message and does not deduplicate sends. A definite rejection is stored as a failure and is not
///     retried automatically.
/// </summary>
public sealed class SendTenantInvitationHandler(TenantInvitationDeliverySupport support, IImmutableContentStore content,
    IAggregateReader reader, ITenantInvitationDelivery delivery, EmailChallengeTokenKeys tokenKeys, TimeProvider clock)
    : IRequestHandler<SendTenantInvitation, ReceiverOutcome>
{
    /// <summary>Failure code stored when the protected key cannot reproduce the frozen token.</summary>
    public const string KeyUnavailable = "key_unavailable";

    /// <summary>Failure code stored when the provider rejected or could not take the message.</summary>
    public const string DeliveryFailed = "delivery_failed";

    /// <summary>Failure code stored when a prior worker stopped before recording the provider outcome.</summary>
    public const string OutcomeNotRecorded = "outcome_not_recorded";

    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<SendTenantInvitation> context,
        CancellationToken ct)
    {
        var request = context.Request;
        var verified = await support.VerifyAsync(request.Source, request, ct).ConfigureAwait(false);
        if (!verified.IsSuccess)
            return Result<ReceiverOutcome>.Failure(verified.Error!);
        var invited = verified.Value!.Facts;
        var reference = TenantInvitationDeliverySupport.Reference(verified.Value);
        var payload = await ReadPayloadAsync(request, invited, ct).ConfigureAwait(false);
        if (payload is null)
            return TenantInvitationDeliverySupport.Invalid("The frozen payload does not match the invitation.");

        var attemptId = TenantInvitationDeliveryRecord.AttemptIdFor(request.InvitationId);
        var record = await support.UpdateAsync(request.TenantId, request.InvitationId, static current => current, ct)
            .ConfigureAwait(false);
        if (record.IsTerminal)
            return Result<ReceiverOutcome>.Success(new ReceiverOutcome.Replayed(reference));
        if (record.Attempt(attemptId) is { } priorAttempt)
        {
            if (priorAttempt.Result == TenantInvitationDeliveryAttempt.InFlight)
                await support.UpdateAsync(request.TenantId, request.InvitationId,
                    current => current.Attempt(attemptId) is { Result: TenantInvitationDeliveryAttempt.InFlight }
                        ? current.WithResult(attemptId, TenantInvitationDeliveryAttempt.Unknown, OutcomeNotRecorded,
                            clock.GetUtcNow())
                        : current, ct).ConfigureAwait(false);
            return Result<ReceiverOutcome>.Success(new ReceiverOutcome.Applied(reference));
        }

        var moot = await MootReasonAsync(request, invited, ct).ConfigureAwait(false);
        if (moot is not null)
            return TenantInvitationDeliverySupport.Superseded(moot);

        var now = clock.GetUtcNow();
        await support.UpdateAsync(request.TenantId, request.InvitationId, current => current.Begin(attemptId, now), ct)
            .ConfigureAwait(false);
        var (result, code) = await SendAsync(attemptId, payload, ct).ConfigureAwait(false);
        await support.UpdateAsync(request.TenantId, request.InvitationId,
            current => current.Attempt(attemptId) is { Result: TenantInvitationDeliveryAttempt.InFlight }
                ? current.WithResult(attemptId, result, code, clock.GetUtcNow())
                : current, ct).ConfigureAwait(false);
        return Result<ReceiverOutcome>.Success(new ReceiverOutcome.Applied(reference));
    }

    async Task<TenantInvitationDeliveryPayload?> ReadPayloadAsync(SendTenantInvitation request, TenantMemberInvited invited,
        CancellationToken ct)
    {
        try
        {
            var payload = await content.ReadJsonAsync<TenantInvitationDeliveryPayload>(request.TenantId.ToString(),
                request.Payload, ct).ConfigureAwait(false);
            return payload == TenantInvitationDeliveryPayload.Of(invited) ? payload : null;
        }
        catch (ImmutableContentIntegrityException)
        {
            return null;
        }
    }

    /// <summary>Why the send no longer applies: the offer expired, was accepted, or lost its mailbox to a newer invitation.</summary>
    async Task<string?> MootReasonAsync(SendTenantInvitation request, TenantMemberInvited invited, CancellationToken ct)
    {
        if (clock.GetUtcNow() >= invited.ExpiresAt)
            return "expired";
        var invitation = await reader.HydrateAsync(new TenantInvitation(request.TenantId, request.InvitationId), ct)
            .ConfigureAwait(false);
        if (invitation.IsAccepted)
            return "accepted";
        if (invitation.IsExpiredAt(clock.GetUtcNow()))
            return "expired";
        var claim = await reader.HydrateAsync(new TenantInvitationMailboxClaim(request.TenantId, invited.EmailAddress), ct)
            .ConfigureAwait(false);
        return claim.Holder != Uuid.Empty && claim.Holder != request.InvitationId ? "superseded" : null;
    }

    async Task<(string Result, string? FailureCode)> SendAsync(Uuid attemptId, TenantInvitationDeliveryPayload payload,
        CancellationToken ct)
    {
        // The payload carries only the token digest; the key must reproduce exactly the token that was frozen.
        if (payload.TokenKeyId is null ||
            !tokenKeys.TryDeriveInvitation(payload.TokenKeyId, payload.InvitationId, payload.TenantId,
                payload.EmailAddress, payload.ExpiresAt, out var token) ||
            !CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(token!)),
                Convert.FromHexString(payload.TokenHash)))
            return (TenantInvitationDeliveryAttempt.Rejected, KeyUnavailable);

        try
        {
            await delivery.SendAsync(attemptId, payload.TenantId, payload.EmailAddress, token!, ct).ConfigureAwait(false);
            return (TenantInvitationDeliveryAttempt.Accepted, null);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (TenantInvitationDeliveryException exception)
        {
            return (exception.Result, exception.FailureCode);
        }
        catch (Exception)
        {
            // Provider failures may carry recipient addresses or secrets; only the stable code is kept.
            return (TenantInvitationDeliveryAttempt.Rejected, DeliveryFailed);
        }
    }
}
