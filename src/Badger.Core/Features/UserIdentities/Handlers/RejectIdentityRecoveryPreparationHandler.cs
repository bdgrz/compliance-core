using Cntryl.Portia;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Commands;
using Badger.Features.Content.Persistence;
namespace Badger.Features.UserIdentities.Handlers;

/// <summary>
///     Rejects a prepared recovery before acceptance. The named conflict is proven again against the authoritative
///     identity slot, so a rejection can only follow a definite competing association or revocation. An accepted
///     swap rejects this command and completes forward.
/// </summary>
public sealed class RejectIdentityRecoveryPreparationHandler(IdentityRecoveryReceiverSupport support)
    : IRequestHandler<RejectIdentityRecoveryPreparation, ReceiverOutcome>
{
    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(
        IRequestContext<RejectIdentityRecoveryPreparation> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.Generation != IdentityRecovery.FrozenGeneration)
            return IdentityRecoveryReceiverSupport.Invalid<ReceiverOutcome>("The generation is not the frozen generation.");
        var recovery = await support.Reader.HydrateAsync(IdentityRecoveryReceiverSupport.RecoveryOf(request.ChallengeId),
            ct).ConfigureAwait(false);
        if (recovery.State == IdentityRecovery.Stage.None)
            return IdentityRecoveryReceiverSupport.Wait("The recovery is not prepared yet.");
        IdentityRecoveryIntent intent;
        IdentityRecoveryConflictProof conflict;
        try
        {
            intent = await support.Content.ReadJsonAsync<IdentityRecoveryIntent>(IdentityRecoveryReceiverSupport.Realm,
                recovery.Intent!, ct).ConfigureAwait(false);
            conflict = await support.Content.ReadJsonAsync<IdentityRecoveryConflictProof>(
                IdentityRecoveryReceiverSupport.Realm, request.ConflictProof, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return IdentityRecoveryReceiverSupport.Invalid<ReceiverOutcome>($"The content does not verify: {exception.Message}");
        }

        var slot = conflict.Role == RecoveryIdentityRole.Old ? intent.OldIdentityId : intent.ReplacementIdentityId;
        if (conflict.IdentityId != slot)
            return IdentityRecoveryReceiverSupport.Invalid<ReceiverOutcome>("The conflict does not name a slot of this recovery.");
        var target = recovery.Stream;
        var provenance = new OperationProvenance(request.CommandId, request.ChallengeId, null,
            nameof(RejectIdentityRecoveryPreparation), intent.Header.OriginalActor, target,
            intent.ChallengeId.ToString(), null, intent.Header.AuthoredIntentSha256, intent.Header.AcceptedAt, target,
            target);
        return await support.ApplyAsync<IdentityRecovery, UserIdentity>(
            () => IdentityRecoveryReceiverSupport.RecoveryOf(request.ChallengeId, request.CommandId),
            current => current.Acceptance, AcceptedOperationBinding.Of(provenance),
            async (_, cancel) => Result<UserIdentity>.Success(await support.Reader.HydrateAsync(
                new UserIdentity(conflict.IdentityId, request.ChallengeId), cancel).ConfigureAwait(false)),
            (current, identity) =>
            {
                if (current.State is IdentityRecovery.Stage.Accepted or IdentityRecovery.Stage.Completed)
                    return IdentityRecoveryReceiverSupport.Invalid<ReceiverOutcome>(
                        "An accepted swap cannot be rejected; it completes forward.");
                // A replay was already decided above; a new rejection needs the conflict proven right now.
                var decision = identity.DecideProtection(request.ChallengeId, intent.AccountId, conflict.Role,
                    intent.ReplacementIdentityId);
                return decision.Outcome == UserIdentity.ProtectionOutcome.Conflict
                    ? default(Result<ReceiverOutcome>?)
                    : IdentityRecoveryReceiverSupport.Invalid<ReceiverOutcome>(
                        "The named association conflict cannot be proven against the authoritative identity.");
            },
            (current, _) => current.Reject(provenance, recovery.Intent!, request.ConflictProof), context, ct)
            .ConfigureAwait(false);
    }
}
