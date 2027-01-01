using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Commands;
namespace Badger.Features.UserIdentities.Handlers;

/// <summary>
///     Revokes the old identity to the replacement, and only with the authoritative registration proof of that
///     replacement. An old identity already revoked to the same replacement returns the existing revocation without
///     appending; one revoked to another identity is a permanent conflict.
/// </summary>
public sealed class RevokeRecoveredOldIdentityHandler(IdentityRecoveryReceiverSupport support, TimeProvider clock)
    : IRequestHandler<RevokeRecoveredOldIdentity, ReceiverOutcome>
{
    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<RevokeRecoveredOldIdentity> context,
        CancellationToken ct)
    {
        var request = context.Request;
        var verified = await support.VerifyRecoveryFactAsync(request.Source, request, ct).ConfigureAwait(false);
        if (!verified.IsSuccess)
            return Result<ReceiverOutcome>.Failure(verified.Error!);
        var intent = await support.ReadIntentAsync(request, ct).ConfigureAwait(false);
        if (!intent.IsSuccess)
            return Result<ReceiverOutcome>.Failure(intent.Error!);
        var frozen = intent.Value!;
        var stream = IdentityRecoveryReceiverSupport.IdentityStream(frozen.OldIdentityId);
        if (request.Target != stream || request.OldIdentityId != frozen.OldIdentityId ||
            request.ReplacementIdentityId != frozen.ReplacementIdentityId)
            return IdentityRecoveryReceiverSupport.Invalid<ReceiverOutcome>("The command does not match the frozen identities.");
        var registration = await support.VerifySourceAsync(request.ReplacementRegistrationProof, ct).ConfigureAwait(false);
        if (!registration.IsSuccess)
            return Result<ReceiverOutcome>.Failure(registration.Error!);
        var registered = registration.Value!;
        if (registered.Source != IdentityRecoveryReceiverSupport.IdentityStream(frozen.ReplacementIdentityId) ||
            registered.Facts.UserId != frozen.AccountId || registered.Facts.Provider != frozen.ReplacementProvider ||
            registered.Facts.Identifier != frozen.ReplacementSubject)
            return IdentityRecoveryReceiverSupport.Invalid<ReceiverOutcome>(
                "The registration proof is not the replacement identity of this account.");

        var provenance = IdentityRecoveryReceiverSupport.Provenance(request, nameof(RevokeRecoveredOldIdentity), stream,
            frozen, verified.Value!.EventId);
        return await support.ApplyAsync(
            () => new UserIdentity(frozen.OldIdentityId, request.CommandId, nameof(RevokeRecoveredOldIdentity), request.ChallengeId),
            identity => identity.Acceptance, AcceptedOperationBinding.Of(provenance),
            identity =>
            {
                if (!identity.IsRegistered || identity.UserId != frozen.AccountId)
                    return IdentityRecoveryReceiverSupport.Invalid<ReceiverOutcome>(
                        "The old identity is not linked to the recovering account.");
                if (!identity.IsRevoked)
                    return null;
                return identity.ReplacementIdentityId == frozen.ReplacementIdentityId
                    ? Result<ReceiverOutcome>.Success(new ReceiverOutcome.Replayed(NativeFactReference.Of(stream,
                        identity.RevocationFact!)))
                    : IdentityRecoveryReceiverSupport.Invalid<ReceiverOutcome>(
                        "The old identity was revoked in favor of another identity.");
            },
            (UserIdentity identity) => identity.RevokeRecovered(provenance, request.Intent, request.ChallengeId,
                frozen.ReplacementIdentityId, clock.GetUtcNow()), context, ct).ConfigureAwait(false);
    }
}
