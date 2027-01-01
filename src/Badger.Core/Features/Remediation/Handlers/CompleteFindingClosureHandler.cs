using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Processes;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Independence.Contracts;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Processes;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Processes;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Remediation.Services;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Handlers;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Commands;
using Badger.Features.Remediation.Events;
using Badger.Features.Remediation.Readers;
namespace Badger.Features.Remediation.Handlers;

/// <summary>
///     Appends <see cref="FindingClosedV2" /> once every admitted action is held under this closure's grant. The held
///     completion proofs are re-derived from the authoritative actions and must equal the manifest the command carries;
///     the exact waiver proof, when one was required, is verified again at the declared decision instant. A closure that
///     was canceled is a terminal no-op, a waiver that no longer verifies is a permanent mismatch that aborts the
///     closure, and a grant that is not visible yet is a transient wait. The closed finding is appended before any use
///     is settled.
/// </summary>
sealed class CompleteFindingClosureHandler(IAggregateReader reader, IAggregateExecutor executor,
    IImmutableContentStore content, ISeparationOfDutiesWaiverProofResolver waivers, FindingClosureVerifier verifier,
    FindingClosureFences fences, FindingReader findings, TimeProvider clock)
    : IRequestHandler<CompleteFindingClosure, ReceiverOutcome>
{
    const int MaximumAttempts = 4;

    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<CompleteFindingClosure> context,
        CancellationToken ct)
    {
        var command = context.Request;
        if (command.CommandId == Uuid.Empty || command.OperationId == Uuid.Empty)
            return SourceUseReceiverSupport.Permanent("The completion names another operation.");
        var closure = await verifier.VerifyAcceptedAsync(command.Source, command.Intent, command.OperationId,
            command.CommandId, ct).ConfigureAwait(false);
        if (closure.Error is not null)
            return Result<ReceiverOutcome>.Failure(closure.Error);
        var (finding, intent, decision, tenant) = (closure.Finding!, closure.Intent!, closure.Decision!, closure.TenantId);
        if (command.Target != finding.Stream || command.FindingId != intent.ParentId ||
            command.Generation != (long)intent.ParentGeneration)
            return SourceUseReceiverSupport.Permanent("The completion differs from the frozen closure intent.");

        var now = clock.GetUtcNow();
        var provenance = FindingClosureEffects.Child(command.CommandId, nameof(CompleteFindingClosure),
            command.Source.EventId, intent.Header, finding.Stream, now);
        var binding = AcceptedOperationBinding.Of(provenance);
        async ValueTask<Result<ReceiverOutcome>> SettleWithdrawalAsync(Result<ReceiverOutcome> outcome)
        {
            if (!outcome.IsSuccess || outcome.Value is not ReceiverOutcome.Superseded { Evidence: { } terminal })
                return outcome;
            var ended = await verifier.VerifyTerminalAsync(terminal, command.Intent, command.OperationId, command.CommandId, ct)
                .ConfigureAwait(false);
            if (ended.Error is not null)
                return Result<ReceiverOutcome>.Failure(ended.Error);
            if (ended.Finding!.TerminalClosure(command.OperationId) is not FindingClosureWithdrawn)
                return outcome;
            var settled = await fences.SettleCanceledAsync(ended, terminal, command.Source, command.Intent, context, ct)
                .ConfigureAwait(false);
            return settled.IsSuccess ? outcome : settled;
        }
        if (Decide(finding, binding, command.OperationId) is { } early)
            return await SettleWithdrawalAsync(early).ConfigureAwait(false);

        var held = await FindingClosureProofs.HeldAsync(reader, content, finding, intent, decision, tenant,
            command.CommandId, ct).ConfigureAwait(false);
        if (!held.IsSuccess)
            return Result<ReceiverOutcome>.Failure(held.Error!);
        var proofs = await FindingContent.WriteDeterministicAsync(content, tenant, command.CommandId,
            FindingContent.ProofsSchema, held.Value!, ct).ConfigureAwait(false);
        if (proofs != command.ActionProofManifest)
            return SourceUseReceiverSupport.Permanent(
                "The held completion proofs differ from the manifest the closure was completed with.");

        if (intent.WaiverProof is { } waiverReference)
        {
            SeparationOfDutiesWaiverProof proof;
            try
            {
                proof = await FindingContent.ReadAsync<SeparationOfDutiesWaiverProof>(content, tenant, waiverReference, ct)
                    .ConfigureAwait(false);
            }
            catch (ImmutableContentIntegrityException exception)
            {
                return Result<ReceiverOutcome>.Failure(new RequestError(RequestErrorKind.Conflict,
                    $"The frozen waiver proof cannot be verified: {exception.Message}", exception is ImmutableContentUnavailableException));
            }

            var verified = await waivers.VerifyAsync(proof, intent.Header.AcceptedAt, ct).ConfigureAwait(false);
            if (!verified.IsSuccess)
                return verified.Error!.IsTransient
                    ? Result<ReceiverOutcome>.Failure(verified.Error)
                    : await fences.AbortAsync(closure, command.Source, command.Intent,
                        "The separation-of-duties waiver proof no longer verifies.", null, context, ct).ConfigureAwait(false);
        }

        var view = new FindingClosureView(decision.DecisionId, decision.VerificationRationale, decision.ResolutionEvidence,
            decision.Rationale, decision.CloserMemberId, decision.ClosedBy, decision.DecidedAt,
            decision.SeparationOfDutiesWaiverId, decision.Review?.ClosureId, decision.Review?.ProposalRevision,
            decision.ProposalSource is { } proposalSource && closure.History!.FactById(proposalSource.EventId) is FindingClosureProposed proposal
                ? proposal.Terms.ResolutionEvidence : null);
        var current = await findings.ComposeAsync(finding, now, ct).ConfigureAwait(false);
        var after = FindingViews.WithClosure(current!, view, finding.Revision + 1, now);
        var closureContent = await FindingContent.WriteDeterministicAsync(content, tenant, command.CommandId,
            FindingContent.ClosureSchema, view, ct).ConfigureAwait(false);
        var (_, result) = await FindingContent.FreezeAsync(content, tenant, FindingContent.ViewSchema, after, ct)
            .ConfigureAwait(false);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var step = await executor.ExecuteAsync(new FindingAggregate(tenant, decision.ProgramId, finding.FindingId,
                    command.CommandId, command.OperationId), fresh =>
                    {
                        if (Decide(fresh, binding, command.OperationId) is { } decided)
                            return AggregateOutcome.Discard(Result<Decided>.Success(new Decided(decided)));
                        var raised = fresh.CompleteClosure(provenance, closureContent, proofs, command.Intent, result);
                        return raised.IsSuccess
                            ? AggregateOutcome.Commit(Result<Decided>.Success(new Decided(
                                SourceUseReceiverSupport.Applied(NativeFactReference.Of(fresh.Stream,
                                    fresh.Closed!)))))
                            : AggregateOutcome.Discard(Result<Decided>.Failure(raised.Error!));
                    }, context, ct).ConfigureAwait(false);
                return await SettleWithdrawalAsync(step.IsSuccess ? step.Value!.Outcome : Result<ReceiverOutcome>.Failure(step.Error!))
                    .ConfigureAwait(false);
            }
            catch (EventStreamConcurrencyException) when (attempt < MaximumAttempts)
            {
                // The finding changed concurrently; rehydrate and decide again.
            }
        }
    }

    /// <summary>An exact replay, or a closure that was canceled and so can never close the finding.</summary>
    static Result<ReceiverOutcome>? Decide(FindingAggregate finding, AcceptedOperationBinding binding, Uuid operationId)
    {
        switch (finding.Acceptance.Decide(binding))
        {
            case NativeAcceptanceDecision.Replayed:
                return SourceUseReceiverSupport.Replayed(NativeFactReference.Of(finding.Stream,
                    finding.Acceptance.SelectedFact!));
            case NativeAcceptanceDecision.Conflict:
                return Result<ReceiverOutcome>.Failure(AcceptedAppendResult.ConflictError);
        }

        return finding.TerminalClosure(operationId) switch
        {
            FindingClosureCanceled canceled => SourceUseReceiverSupport.Superseded(
                "The closure was canceled; its fence stands.", NativeFactReference.Of(finding.Stream, canceled)),
            FindingClosureWithdrawn withdrawn => SourceUseReceiverSupport.Superseded(
                "The proposal was withdrawn; its review fence stands.", NativeFactReference.Of(finding.Stream, withdrawn)),
            FindingClosedV2 => SourceUseReceiverSupport.Permanent("The finding was closed by another operation."),
            _ => default(Result<ReceiverOutcome>?),
        };
    }

    sealed record Decided(Result<ReceiverOutcome> Outcome);
}
