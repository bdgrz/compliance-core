using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Policies.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Services;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Models;
using Badger.Features.SourceUse.Processes;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Evidence.Commands;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Handlers;
using Badger.Features.Providers.Projections;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Events;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Risks.Processes;

/// <summary>
///     Ends a pending review that can definitely never decide the completion: the review is canceled first, which
///     fences the delayed decision against late delivery, and only then is every evidence request use settled as
///     canceled, including the uses that were never acquired, so a delayed acquisition is refused. All effects use the
///     deterministic command ids the process driver would use, so a later driver step replays them. A review that
///     already decided recovers forward. Nothing is inferred from missing native state.
/// </summary>
sealed class RiskActionReviewFences(IRequestBus bus, IImmutableContentStore content)
{
    public async ValueTask<Result<ReceiverOutcome>> AbortAsync(RiskActionReview review, NativeFactReference source,
        ImmutableContentRef intentReference, string reason, Uuid? evidenceRequestId, IExecutionContext context,
        CancellationToken ct)
    {
        var (action, intent, decision) = (review.Action!, review.Intent!, review.Decision!);
        var accepted = action.AcceptedReview(intent.Header.RootOperationId)
            ?? throw new InvalidOperationException("A fence needs the accepted review.");
        var episode = intent.Header.Episode;
        var proof = action.TerminalReview(intent.Header.RootOperationId) is RiskTreatmentActionCompletionReviewCanceled canceledReview
            ? canceledReview.SourceProofs ?? throw new ImmutableContentIntegrityException("The cancellation has no exact failure proof.")
            : await FindingContent.WriteAsync(content, review.TenantId, RiskContent.FailureSchema,
                new RiskActionReviewFailureProof(decision.ProgramId, decision.RiskId, intent.ActionId, reason,
                    evidenceRequestId, source, intent.Header.RootOperationId, accepted.Generation, intentReference), ct)
                .ConfigureAwait(false);
        var abortId = RiskActionReviewEffects.ReceiverCommandId(source.EventId, nameof(AbortRiskTreatmentActionReview),
            null, episode);
        var aborted = await bus.SendAsync(new AbortRiskTreatmentActionReview(abortId, intent.Header.RootOperationId,
            action.Stream, accepted.Generation, 0, proof), context, ct).ConfigureAwait(false);
        if (!aborted.IsSuccess)
            return aborted;
        // A review that already decided the completion recovers forward: its own settlement releases the uses.
        if (aborted.Value is not (ReceiverOutcome.Applied or ReceiverOutcome.Replayed))
            return aborted;
        var canceled = aborted.Value switch
        {
            ReceiverOutcome.Applied applied => applied.Fact,
            ReceiverOutcome.Replayed replayed => replayed.Fact,
            _ => throw new InvalidOperationException("An abort that was not applied is handled above."),
        };
        var settled = await SettleCanceledAsync(review, canceled, source, intentReference, context, ct)
            .ConfigureAwait(false);
        return settled.IsSuccess ? SourceUseReceiverSupport.Superseded(reason, canceled) : settled;
    }

    /// <summary>Settles every evidence request use of a canceled review as canceled, in canonical key order.</summary>
    public async ValueTask<Result<ReceiverOutcome>> SettleCanceledAsync(RiskActionReview review,
        NativeFactReference canceled, NativeFactReference source, ImmutableContentRef intentReference,
        IExecutionContext context, CancellationToken ct)
    {
        var (action, intent, decision) = (review.Action!, review.Intent!, review.Decision!);
        var tenant = review.TenantId;
        var generation = action.AcceptedReview(intent.Header.RootOperationId)?.Generation ?? 0;
        IReadOnlyList<ReviewedEvidenceRequest> cited;
        try
        {
            cited = await ImmutableSelectionManifests.ReadAsync<ReviewedEvidenceRequest>(content, tenant.ToString(),
                intent.CompletionEvidence, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result<ReceiverOutcome>.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The cited evidence manifest cannot be verified: {exception.Message}", exception is ImmutableContentUnavailableException));
        }

        foreach (var item in cited.OrderBy(item => RiskActionReviewEffects.EvidenceKey(tenant, decision.ProgramId,
                     item.EvidenceRequestId), Badger.Features.Kernel.Services.StreamKeyOrder.Instance))
        {
            var request = new EvidenceRequest(tenant, decision.ProgramId, item.EvidenceRequestId);
            var key = RiskActionReviewEffects.EvidenceKey(tenant, decision.ProgramId, item.EvidenceRequestId);
            var settlementId = RiskActionReviewEffects.ReceiverCommandId(source.EventId,
                nameof(SettleEvidenceRequestActionCompletionUse), key, intent.Header.Episode);
            var settled = await bus.SendAsync(new SettleEvidenceRequestActionCompletionUse(settlementId, canceled,
                request.Stream, intent.Header.RootOperationId, generation, null, intentReference,
                item.EvidenceRequestId, intent.ActionId, decision.ProgramId, SourceUseSettlementDisposition.Canceled),
                context, ct).ConfigureAwait(false);
            if (!settled.IsSuccess)
                return settled;
        }

        return SourceUseReceiverSupport.Applied(canceled);
    }
}
