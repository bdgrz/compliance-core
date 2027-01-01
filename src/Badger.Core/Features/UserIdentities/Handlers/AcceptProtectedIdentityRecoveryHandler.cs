using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Commands;
namespace Badger.Features.UserIdentities.Handlers;

/// <summary>
///     Accepts the swap only now: both identity slots carry the exact protection proofs and are still protected.
///     A rejected preparation or a settled slot makes a delayed acceptance a terminal no-op.
/// </summary>
public sealed class AcceptProtectedIdentityRecoveryHandler(IdentityRecoveryReceiverSupport support)
    : IRequestHandler<AcceptProtectedIdentityRecovery, ReceiverOutcome>
{
    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(
        IRequestContext<AcceptProtectedIdentityRecovery> context, CancellationToken ct)
    {
        var request = context.Request;
        var verified = await support.VerifyRecoveryFactAsync(request.Source, request, ct).ConfigureAwait(false);
        if (!verified.IsSuccess)
            return Result<ReceiverOutcome>.Failure(verified.Error!);
        var intent = await support.ReadIntentAsync(request, ct).ConfigureAwait(false);
        if (!intent.IsSuccess)
            return Result<ReceiverOutcome>.Failure(intent.Error!);
        var frozen = intent.Value!;
        var target = IdentityRecoveryReceiverSupport.RecoveryOf(request.ChallengeId).Stream;
        if (request.Target != target)
            return IdentityRecoveryReceiverSupport.Invalid<ReceiverOutcome>("The command does not target this recovery.");
        var proofs = await support.VerifyProtectionAsync(request.ProtectionProofs, request, frozen, ct)
            .ConfigureAwait(false);
        if (!proofs.IsSuccess)
            return Result<ReceiverOutcome>.Failure(proofs.Error!);

        var provenance = IdentityRecoveryReceiverSupport.Provenance(request, nameof(AcceptProtectedIdentityRecovery),
            target, frozen, verified.Value!.EventId);
        return await support.ApplyAsync<IdentityRecovery, ProtectedSlots>(
            () => IdentityRecoveryReceiverSupport.RecoveryOf(request.ChallengeId, request.CommandId),
            current => current.Acceptance, AcceptedOperationBinding.Of(provenance),
            async (_, cancel) =>
            {
                var old = await support.Reader.HydrateAsync(new UserIdentity(frozen.OldIdentityId, request.ChallengeId), cancel)
                    .ConfigureAwait(false);
                var replacement = await support.Reader.HydrateAsync(new UserIdentity(frozen.ReplacementIdentityId, request.ChallengeId), cancel)
                    .ConfigureAwait(false);
                return Result<ProtectedSlots>.Success(new ProtectedSlots(old, replacement));
            },
            (current, slots) =>
            {
                if (current.State == IdentityRecovery.Stage.Rejected || slots.Old.IsSettledFor(request.ChallengeId) ||
                    slots.Replacement.IsSettledFor(request.ChallengeId))
                    return IdentityRecoveryReceiverSupport.Superseded("The preparation was rejected or its protection settled.");
                return slots.Old.IsProtectedFor(request.ChallengeId) && slots.Replacement.IsProtectedFor(request.ChallengeId)
                    ? default(Result<ReceiverOutcome>?)
                    : IdentityRecoveryReceiverSupport.Wait("A protected slot is not readable yet.");
            },
            (current, _) => current.Accept(provenance, request.Intent, request.ProtectionProofs),
            context, ct).ConfigureAwait(false);
    }

    sealed record ProtectedSlots(UserIdentity Old, UserIdentity Replacement);
}
