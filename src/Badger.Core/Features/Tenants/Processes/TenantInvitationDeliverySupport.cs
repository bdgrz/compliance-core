using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceFacts.Services;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Tenants.Events;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Tenants.Processes;

/// <summary>
///     What the receivers of the invitation delivery process share: verifying the invitation fact behind a command
///     and advancing the delivery record by compare-and-swap.
/// </summary>
public sealed class TenantInvitationDeliverySupport(ISourceFactResolver resolver, ITenantInvitationDeliveryStore deliveries)
{
    const int MaximumAttempts = 8;

    /// <summary>The delivery records the receivers advance.</summary>
    public ITenantInvitationDeliveryStore Deliveries => deliveries;

    /// <summary>The permanent error for a proof or command that does not match the invitation.</summary>
    public static Result<ReceiverOutcome> Invalid(string message) =>
        Result<ReceiverOutcome>.Failure(new RequestError(RequestErrorKind.Conflict, message, false));

    /// <summary>A terminal no-op because a proven later fact makes the step moot.</summary>
    public static Result<ReceiverOutcome> Superseded(string reason) =>
        Result<ReceiverOutcome>.Success(new ReceiverOutcome.Superseded(reason, null));

    /// <summary>The reference to the invitation fact a verified proof names.</summary>
    public static NativeFactReference Reference(VerifiedSourceProof<TenantMemberInvited> verified) =>
        new(verified.Source, verified.EventId, verified.OwnerRevision);

    /// <summary>Re-reads the exact invitation fact; every part of the command must agree with it.</summary>
    public async Task<Result<VerifiedSourceProof<TenantMemberInvited>>> VerifyAsync(
        Badger.Features.Proofs.Models.SourceFactProof<TenantMemberInvited> proof,
        ITenantInvitationDeliveryReceiver request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(proof);
        VerifiedSourceProof<TenantMemberInvited> verified;
        try
        {
            verified = await resolver.VerifyAsync(proof, ct).ConfigureAwait(false);
        }
        catch (SourceFactVerificationException exception)
        {
            return Result<VerifiedSourceProof<TenantMemberInvited>>.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The source proof does not verify: {exception.Message}", false));
        }

        var fact = verified.Facts;
        return fact.TenantId != request.TenantId || fact.InvitationId != request.InvitationId ||
               verified.Source.Realm != request.TenantId.ToString()
            ? Result<VerifiedSourceProof<TenantMemberInvited>>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The invitation fact does not match the delivery command.", false))
            : Result<VerifiedSourceProof<TenantMemberInvited>>.Success(verified);
    }

    /// <summary>Applies <paramref name="change" /> to the current record and stores it, rereading on a lost compare-and-swap.</summary>
    public async Task<TenantInvitationDeliveryRecord> UpdateAsync(Uuid tenantId, Uuid invitationId,
        Func<TenantInvitationDeliveryRecord, TenantInvitationDeliveryRecord> change, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            var current = await deliveries.CreateIfAbsentAsync(TenantInvitationDeliveryRecord.Start(tenantId, invitationId),
                ct).ConfigureAwait(false);
            var next = change(current);
            if (ReferenceEquals(next, current))
                return current;
            try
            {
                return await deliveries.ReplaceAsync(next, current.Version, ct).ConfigureAwait(false);
            }
            catch (ProcessConcurrencyException) when (attempt < MaximumAttempts)
            {
                // Another receiver advanced the record; decide again against its result.
            }
        }
    }
}
