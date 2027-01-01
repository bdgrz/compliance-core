using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Commands;
namespace Badger.Features.UserIdentities.Handlers;

/// <summary>
///     Settles the protection of one identity slot. A completed swap releases its exact matching protection; a
///     rejected preparation fences the slot even when it was never protected, so a delayed protection finds it settled.
/// </summary>
public sealed class SettleRecoveryIdentityProtectionHandler(IdentityRecoveryReceiverSupport support)
    : IRequestHandler<SettleRecoveryIdentityProtection, ReceiverOutcome>
{
    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(
        IRequestContext<SettleRecoveryIdentityProtection> context, CancellationToken ct)
    {
        var request = context.Request;
        var source = request.Source switch
        {
            SettleRecoveryIdentityProtectionSourceProof.CompletedProof completed =>
                await VerifyAsync(completed.Fact, request, ct).ConfigureAwait(false),
            SettleRecoveryIdentityProtectionSourceProof.RejectedProof rejected =>
                await VerifyAsync(rejected.Fact, request, ct).ConfigureAwait(false),
            _ => Result<Uuid>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The source proof is not a recovery settlement fact.", false)),
        };
        if (!source.IsSuccess)
            return Result<ReceiverOutcome>.Failure(source.Error!);
        var intent = await support.ReadIntentAsync(request, ct).ConfigureAwait(false);
        if (!intent.IsSuccess)
            return Result<ReceiverOutcome>.Failure(intent.Error!);
        var frozen = intent.Value!;
        var stream = IdentityRecoveryReceiverSupport.IdentityStream(request.IdentityId);
        if (request.Target != stream || request.IdentityId != frozen.OldIdentityId &&
            request.IdentityId != frozen.ReplacementIdentityId)
            return IdentityRecoveryReceiverSupport.Invalid<ReceiverOutcome>(
                "The command does not name a slot of this recovery.");

        var provenance = IdentityRecoveryReceiverSupport.Provenance(request,
            nameof(SettleRecoveryIdentityProtection), stream, frozen, source.Value);
        return await support.ApplyAsync(
            () => new UserIdentity(request.IdentityId, request.CommandId, nameof(SettleRecoveryIdentityProtection), request.ChallengeId),
            identity => identity.Acceptance, AcceptedOperationBinding.Of(provenance),
            identity => identity.IsSettledFor(request.ChallengeId)
                ? IdentityRecoveryReceiverSupport.Superseded("The slot protection was already settled.")
                : default(Result<ReceiverOutcome>?),
            (UserIdentity identity) => identity.Settle(provenance, request.Intent, request.Source.Proof.RequiredFacts,
                request.ChallengeId, request.Generation), context, ct).ConfigureAwait(false);
    }

    async Task<Result<Uuid>> VerifyAsync<TFact>(SourceFactProof<TFact> proof, SettleRecoveryIdentityProtection request,
        CancellationToken ct) where TFact : DomainEvent, IIdentityRecoveryFact
    {
        var verified = await support.VerifyRecoveryFactAsync(proof, request, ct).ConfigureAwait(false);
        return verified.IsSuccess
            ? Result<Uuid>.Success(verified.Value!.EventId)
            : Result<Uuid>.Failure(verified.Error!);
    }
}
