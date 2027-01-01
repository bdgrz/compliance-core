using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Processes.Models;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Commands;
using Badger.Features.Content.Persistence;
namespace Badger.Features.UserIdentities.Handlers;

/// <summary>
///     Registers the replacement for the account, or returns the verified existing same-account registration without
///     appending so the process continues without waiting for a new event.
/// </summary>
public sealed class RegisterRecoveredIdentityHandler(IdentityRecoveryReceiverSupport support)
    : IRequestHandler<RegisterRecoveredIdentity, ReceiverOutcome>
{
    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<RegisterRecoveredIdentity> context,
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
        var stream = IdentityRecoveryReceiverSupport.IdentityStream(frozen.ReplacementIdentityId);
        if (request.Target != stream || request.AccountId != frozen.AccountId ||
            request.ReplacementIdentityId != frozen.ReplacementIdentityId)
            return IdentityRecoveryReceiverSupport.Invalid<ReceiverOutcome>(
                "The command does not match the frozen replacement.");
        var proofs = await support.VerifyProtectionAsync(request.ProtectionProofManifest, request, frozen, ct)
            .ConfigureAwait(false);
        if (!proofs.IsSuccess)
            return Result<ReceiverOutcome>.Failure(proofs.Error!);
        var provenance = IdentityRecoveryReceiverSupport.Provenance(request, nameof(RegisterRecoveredIdentity), stream,
            frozen, verified.Value!.EventId);
        return await support.ApplyAsync<UserIdentity, RegistrationPreparation>(
            () => new UserIdentity(frozen.ReplacementProvider, frozen.ReplacementSubject, request.CommandId,
                nameof(RegisterRecoveredIdentity), request.ChallengeId),
            identity => identity.Acceptance, AcceptedOperationBinding.Of(provenance),
            async (owner, cancel) =>
            {
                if (owner.IsRegistered)
                    return Result<RegistrationPreparation>.Success(new RegistrationPreparation(null));
                try
                {
                    var proof = await support.Content.ReadJsonAsync<IdentityRecoveryProofProvenance>(
                        IdentityRecoveryReceiverSupport.Realm, frozen.ReplacementProofProvenance, cancel).ConfigureAwait(false);
                    return Result<RegistrationPreparation>.Success(new RegistrationPreparation(proof.AssertedEmail));
                }
                catch (ImmutableContentUnavailableException exception)
                {
                    return Result<RegistrationPreparation>.Failure(new RequestError(RequestErrorKind.Conflict,
                        $"The replacement proof provenance is not visible yet: {exception.Message}", true));
                }
                catch (ImmutableContentIntegrityException exception)
                {
                    return IdentityRecoveryReceiverSupport.Invalid<RegistrationPreparation>(
                        $"The replacement proof provenance does not verify: {exception.Message}");
                }
            },
            (identity, _) =>
            {
                if (!identity.IsRegistered)
                    return null;
                // An existing same-account registration is the authoritative proof; it needs no new event.
                return identity.UserId == request.AccountId && !identity.IsRevoked
                    ? Result<ReceiverOutcome>.Success(new ReceiverOutcome.Replayed(NativeFactReference.Of(stream,
                        identity.RegistrationFact!)))
                    : IdentityRecoveryReceiverSupport.Invalid<ReceiverOutcome>(
                        "The replacement identity is registered to another account or revoked.");
            },
            (identity, prepared) => identity.RegisterRecovered(provenance, request.Intent, request.ChallengeId,
                request.AccountId, prepared.AssertedEmail), context, ct).ConfigureAwait(false);
    }

    sealed record RegistrationPreparation(string? AssertedEmail);
}
