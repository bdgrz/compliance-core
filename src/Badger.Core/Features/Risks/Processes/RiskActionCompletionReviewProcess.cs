using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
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
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Policies.Rules;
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
using Badger.Features.SourceFacts.Services;
using Badger.Features.SourceUse.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Evidence.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Events;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Risks.Processes;

/// <summary>
///     The ordered risk action completion review process: hold every cited evidence request in canonical stream-key
///     order, record the review decision once all are held, then settle every use as released after the decision. The
///     root is the review acceptance, so the complete intent exists on the action before any evidence request is
///     touched; a request that is not visible yet is a wait, not a failure. A permanent proof mismatch cancels the
///     review through <see cref="RiskActionReviewFences" />, which also settles every use as canceled. Recovery after
///     that cancellation fences the review again and settles every use before the process becomes terminal.
/// </summary>
static class RiskActionCompletionReviewProcess
{
    public const string Acquire = "acquire";
    public const string Complete = "complete";
    public const string Settle = "settle";

    public static ProcessDefinition Definition() => new(RiskActionReviewEffects.ProcessName,
        [nameof(RiskTreatmentActionCompletionReviewAccepted)], true,
        [
            new ProcessStageDefinition(Acquire, [nameof(AuthorizeEvidenceRequestActionCompletionUse)]),
            new ProcessStageDefinition(Complete, [nameof(CompleteRiskTreatmentActionReview)]),
            new ProcessStageDefinition(Settle, [nameof(SettleEvidenceRequestActionCompletionUse)]),
        ], [nameof(AbortRiskTreatmentActionReview)], Receiver);

    static async ValueTask<IRequest<ReceiverOutcome>?> Receiver(ProcessStep step, IServiceProvider services,
        CancellationToken ct)
    {
        var record = step.Record;
        var tenant = Uuid.Parse(record.Key.Realm, System.Globalization.CultureInfo.InvariantCulture);
        var content = services.GetRequiredService<IImmutableContentStore>();
        var reader = services.GetRequiredService<IAggregateReader>();
        RiskActionCompletionReviewIntent intent;
        RiskActionReviewDecision decision;
        IReadOnlyList<ReviewedEvidenceRequest> cited;
        IReadOnlyList<SourceUseRequirement> uses;
        try
        {
            intent = await FindingContent.ReadAsync<RiskActionCompletionReviewIntent>(content, tenant, record.Intent, ct)
                .ConfigureAwait(false);
            decision = await FindingContent.ReadAsync<RiskActionReviewDecision>(content, tenant, intent.AuthoredReview,
                ct).ConfigureAwait(false);
            cited = await ImmutableSelectionManifests.ReadAsync<ReviewedEvidenceRequest>(content, record.Key.Realm,
                intent.CompletionEvidence, ct).ConfigureAwait(false);
            uses = await ImmutableSelectionManifests.ReadAsync<SourceUseRequirement>(content, record.Key.Realm,
                intent.RequiredSourceUses, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentUnavailableException exception)
        {
            throw new SourceFactUnavailableException($"The frozen review cannot be verified yet: {exception.Message}");
        }

        var root = record.Key.RootOperationId;
        var action = await reader.HydrateAsync(new RiskTreatmentAction(tenant, decision.ProgramId, decision.RiskId,
            intent.ActionId, selectedReviewRoot: root), ct).ConfigureAwait(false);
        if (action.AcceptedReview(root) is not { } accepted)
            throw new SourceFactUnavailableException("The accepted review is not visible yet.");
        var generation = accepted.Generation;
        switch (step.Receiver)
        {
            case nameof(AuthorizeEvidenceRequestActionCompletionUse):
                {
                    if (step.Target is null)
                        return null;
                    var item = EvidenceOf(step, tenant, decision, cited);
                    var evidence = new EvidenceRequest(tenant, decision.ProgramId, item.EvidenceRequestId);
                    var requirement = uses.First(use => use.SourceOwner == evidence.Stream);
                    return new AuthorizeEvidenceRequestActionCompletionUse(step.CommandId, record.Source,
                        evidence.Stream, root, generation, null, record.Intent, item.EvidenceRequestId,
                        item.Fulfilment.EventId, requirement.ResourceRevision, intent.ActionId, decision.ProgramId);
                }
            case nameof(CompleteRiskTreatmentActionReview):
                {
                    var review = new RiskActionReview(null, action, intent, decision, tenant);
                    ImmutableContentRef proofs;
                    if (action.TerminalReview(root) is { } terminal)
                    {
                        // A terminal receiver decides before reading proofs; settled grants must never block replay.
                        proofs = await FindingContent.WriteDeterministicAsync(content, tenant,
                            Uuid.CreateVersion5(terminal.Metadata.EventId, "terminal-recovery-proofs"),
                            RiskContent.ProofsSchema, (IReadOnlyList<EvidenceUseProof>)[], ct).ConfigureAwait(false);
                    }
                    else
                    {
                        var held = await RiskActionReviewProofs.HeldAsync(reader, content, review, generation,
                            step.CommandId, ct).ConfigureAwait(false);
                        if (!held.IsSuccess)
                        {
                            if (held.Error!.IsTransient)
                                throw new SourceFactUnavailableException(held.Error.Message);
                            throw new ImmutableContentIntegrityException(held.Error.Message);
                        }
                        proofs = await FindingContent.WriteDeterministicAsync(content, tenant, step.CommandId,
                            RiskContent.ProofsSchema, held.Value!, ct).ConfigureAwait(false);
                    }
                    return new CompleteRiskTreatmentActionReview(step.CommandId, record.Source, action.Stream, root,
                        generation, null, record.Intent, intent.ActionId, proofs);
                }
            case nameof(SettleEvidenceRequestActionCompletionUse):
                {
                    if (step.Target is null)
                        return null;
                    var terminal = action.TerminalReview(root);
                    var decided = terminal is null
                        ? record.Facts.GetValueOrDefault(nameof(CompleteRiskTreatmentActionReview))
                            ?? throw new SourceFactUnavailableException(
                                "The review decision is not recorded on the process yet.")
                        : NativeFactReference.Of(action.Stream, terminal);
                    var item = EvidenceOf(step, tenant, decision, cited);
                    return new SettleEvidenceRequestActionCompletionUse(step.CommandId, decided,
                        new EvidenceRequest(tenant, decision.ProgramId, item.EvidenceRequestId).Stream, root,
                        generation, null, record.Intent, item.EvidenceRequestId, intent.ActionId, decision.ProgramId,
                        terminal is RiskTreatmentActionCompletionReviewCanceled
                            ? SourceUseSettlementDisposition.Canceled
                            : SourceUseSettlementDisposition.IrreversibleDecision);
                }
            case nameof(AbortRiskTreatmentActionReview):
                {
                    var proof = action.TerminalReview(root) is RiskTreatmentActionCompletionReviewCanceled canceled
                        ? canceled.SourceProofs ?? throw new SourceFactVerificationException(
                            "The review cancellation has no failure proof.")
                        : await FindingContent.WriteDeterministicAsync(content, tenant,
                            Uuid.CreateVersion5(record.Source.EventId, "process-abort-proof"), RiskContent.FailureSchema,
                            new RiskActionReviewFailureProof(decision.ProgramId, decision.RiskId, intent.ActionId,
                                record.Note ?? "The review process was aborted.", null, record.Source, root, generation, record.Intent), ct).ConfigureAwait(false);
                    return new AbortRiskTreatmentActionReview(step.CommandId, root, action.Stream, generation, 0, proof);
                }
            default:
                throw new InvalidOperationException($"{step.Receiver} is not a completion review receiver.");
        }
    }

    static ReviewedEvidenceRequest EvidenceOf(ProcessStep step, Uuid tenant, RiskActionReviewDecision decision,
        IReadOnlyList<ReviewedEvidenceRequest> cited) =>
        cited.FirstOrDefault(item => RiskActionReviewEffects.EvidenceKey(tenant, decision.ProgramId,
            item.EvidenceRequestId) == step.Target)
        ?? throw new InvalidOperationException($"{step.Target} is not an evidence request of the frozen review.");
}
