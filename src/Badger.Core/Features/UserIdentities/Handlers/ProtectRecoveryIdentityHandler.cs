using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Commands;
namespace Badger.Features.UserIdentities.Handlers;

/// <summary>
///     Protects one identity slot of a prepared recovery. A competing association that is already definite rejects
///     the preparation; another recovery of the same account holding the slot is a wait; a slot whose protection for
///     this challenge was already settled, and a rejected preparation, make a delayed protection a terminal no-op.
/// </summary>
public sealed class ProtectRecoveryIdentityHandler(IdentityRecoveryReceiverSupport support)
    : IRequestHandler<ProtectRecoveryIdentity, ReceiverOutcome>
{
    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<ProtectRecoveryIdentity> context,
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
        var slot = request.IdentityRole == RecoveryIdentityRole.Old ? frozen.OldIdentityId : frozen.ReplacementIdentityId;
        var stream = IdentityRecoveryReceiverSupport.IdentityStream(request.IdentityId);
        if (request.IdentityId != slot || request.Target != stream || request.AccountId != frozen.AccountId ||
            request.OldIdentityId != frozen.OldIdentityId || request.ReplacementIdentityId != frozen.ReplacementIdentityId)
            return IdentityRecoveryReceiverSupport.Invalid<ReceiverOutcome>(
                "The command does not match the frozen candidate and identity role.");

        var provenance = IdentityRecoveryReceiverSupport.Provenance(request, nameof(ProtectRecoveryIdentity), stream,
            frozen, verified.Value!.EventId);
        return await support.ApplyAsync<UserIdentity, IdentityRecovery>(
            () => new UserIdentity(request.IdentityId, request.CommandId, nameof(ProtectRecoveryIdentity), request.ChallengeId),
            identity => identity.Acceptance, AcceptedOperationBinding.Of(provenance),
            async (_, cancel) => Result<IdentityRecovery>.Success(await support.Reader.HydrateAsync(
                IdentityRecoveryReceiverSupport.RecoveryOf(request.ChallengeId), cancel).ConfigureAwait(false)),
            (identity, recovery) =>
            {
                if (recovery.State == IdentityRecovery.Stage.Rejected)
                    return IdentityRecoveryReceiverSupport.Superseded("The preparation was rejected.");
                var decision = identity.DecideProtection(request.ChallengeId, request.AccountId, request.IdentityRole,
                    frozen.ReplacementIdentityId);
                return decision.Outcome switch
                {
                    UserIdentity.ProtectionOutcome.Proceed => default(Result<ReceiverOutcome>?),
                    UserIdentity.ProtectionOutcome.Wait => IdentityRecoveryReceiverSupport.Wait(decision.Reason),
                    UserIdentity.ProtectionOutcome.Fenced => IdentityRecoveryReceiverSupport.Superseded(decision.Reason),
                    _ => recovery.State == IdentityRecovery.Stage.Prepared
                        ? IdentityRecoveryReceiverSupport.Rejected(decision.Reason)
                        : IdentityRecoveryReceiverSupport.Invalid<ReceiverOutcome>(
                            "An accepted swap cannot be rejected: " + decision.Reason),
                };
            },
            (identity, _) => identity.Protect(provenance, request.Intent, request.Source.RequiredFacts,
                request.ChallengeId, request.AccountId, request.IdentityRole, frozen.ReplacementIdentityId,
                request.Generation), context, ct).ConfigureAwait(false);
    }
}
