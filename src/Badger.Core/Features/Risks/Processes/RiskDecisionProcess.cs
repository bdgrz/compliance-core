using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Processes.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Events;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceUse.Models;
namespace Badger.Features.Risks.Processes;

/// <summary>
///     The ordered process of a residual assessment or a risk acceptance. Acquire holds the exact risk method, risk
///     governance and accepted control treatment the decision relies on, complete records it on the risk evaluation, and
///     settle releases them. When one of them changed first, the decision is canceled and every use is fenced.
/// </summary>
static class RiskDecisionProcess
{
    public static ProcessDefinition Definition() => new(RiskDecisionEffects.ProcessName,
        [nameof(RiskDecisionRequested)], true,
        [
            new ProcessStageDefinition("acquire",
                [nameof(AuthorizeRiskMethodDecisionUse), nameof(AuthorizeRiskGovernanceDecisionUse),
                    nameof(AuthorizeRiskTreatmentDecisionUse)]),
            new ProcessStageDefinition("complete", [nameof(CompleteRiskDecision)]),
            new ProcessStageDefinition("settle",
                [nameof(SettleRiskMethodDecisionUse), nameof(SettleRiskGovernanceDecisionUse),
                    nameof(SettleRiskTreatmentDecisionUse)]),
        ], [nameof(CancelRiskDecision)], CreateReceiverAsync);

    static async ValueTask<IRequest<ReceiverOutcome>?> CreateReceiverAsync(ProcessStep step, IServiceProvider services,
        CancellationToken ct)
    {
        var record = step.Record;
        var content = services.GetRequiredService<IImmutableContentStore>();
        var tenant = Uuid.Parse(record.Key.Realm, System.Globalization.CultureInfo.InvariantCulture);
        var root = record.Key.RootOperationId;
        RiskDecisionIntent intent;
        IReadOnlyList<SourceUseRequirement> requirements;
        try
        {
            intent = await NativeContent.ReadAsync<RiskDecisionIntent>(content, tenant, record.Intent, ct)
                .ConfigureAwait(false);
            requirements = await content.ReadSelectionAsync<SourceUseRequirement>(record.Key.Realm,
                intent.RequiredSourceUses, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentUnavailableException exception)
        {
            throw new SourceFactUnavailableException($"The frozen risk decision is not readable yet: {exception.Message}");
        }

        var method = new RiskMethod(tenant, intent.ProgramId);
        var governance = new RiskGovernance(tenant, intent.ProgramId, intent.RiskId);
        var treatment = intent.ControlId is { } control
            ? new RiskTreatmentAssertion(tenant, intent.ProgramId, intent.RiskId, control)
            : null;
        const long generation = RiskDecisionEffects.Generation;
        switch (step.Receiver)
        {
            case nameof(AuthorizeRiskMethodDecisionUse) when Requirement(method) is { } use:
                return new AuthorizeRiskMethodDecisionUse(step.CommandId, record.Source, method.Stream, root, generation,
                    null, record.Intent, method.Id, use.ContentEvent.EventId, (long)use.ResourceRevision,
                    intent.ProgramId, intent.RiskId);
            case nameof(AuthorizeRiskGovernanceDecisionUse) when Requirement(governance) is { } use:
                return new AuthorizeRiskGovernanceDecisionUse(step.CommandId, record.Source, governance.Stream, root,
                    generation, null, record.Intent, governance.Id, use.ContentEvent.EventId, (long)use.ResourceRevision,
                    intent.ProgramId, intent.RiskId);
            case nameof(AuthorizeRiskTreatmentDecisionUse) when treatment is not null && Requirement(treatment) is { } use:
                return new AuthorizeRiskTreatmentDecisionUse(step.CommandId, record.Source, treatment.Stream, root,
                    generation, null, record.Intent, treatment.Id, use.ContentEvent.EventId, (long)use.ResourceRevision,
                    intent.ProgramId, intent.RiskId, treatment.ControlId);
            case nameof(CompleteRiskDecision):
                return new CompleteRiskDecision(step.CommandId, record.Source, record.Source.Stream, root, record.Intent,
                    intent.RiskId);
            case nameof(CancelRiskDecision):
                return new CancelRiskDecision(step.CommandId, record.Source, record.Source.Stream, root, record.Intent,
                    intent.RiskId, Reason(record.Note));
            case nameof(SettleRiskMethodDecisionUse):
                {
                    var (source, disposition) = await OutcomeAsync().ConfigureAwait(false);
                    return new SettleRiskMethodDecisionUse(step.CommandId, source, method.Stream, root, generation, null,
                        record.Intent, method.Id, intent.ProgramId, intent.RiskId, disposition);
                }
            case nameof(SettleRiskGovernanceDecisionUse):
                {
                    var (source, disposition) = await OutcomeAsync().ConfigureAwait(false);
                    return new SettleRiskGovernanceDecisionUse(step.CommandId, source, governance.Stream, root, generation,
                        null, record.Intent, governance.Id, intent.ProgramId, intent.RiskId, disposition);
                }
            case nameof(SettleRiskTreatmentDecisionUse) when treatment is not null:
                {
                    var (source, disposition) = await OutcomeAsync().ConfigureAwait(false);
                    return new SettleRiskTreatmentDecisionUse(step.CommandId, source, treatment.Stream, root, generation,
                        null, record.Intent, treatment.Id, intent.ProgramId, intent.RiskId, treatment.ControlId,
                        disposition);
                }
            default:
                return null;
        }

        static string Reason(string? note)
        {
            const string marker = " rejected: ";
            var at = note?.IndexOf(marker, StringComparison.Ordinal) ?? -1;
            return at < 0
                ? "A fact the risk decision relies on changed. Reload the risk and request the decision again."
                : note![(at + marker.Length)..];
        }

        SourceUseRequirement? Requirement(Aggregate owner) =>
            requirements.SingleOrDefault(item => item.SourceOwner == owner.Stream);

        async ValueTask<(Badger.Features.NativeOperations.Models.NativeFactReference Source,
            SourceUseSettlementDisposition Disposition)> OutcomeAsync()
        {
            var reader = services.GetRequiredService<IAggregateReader>();
            var evaluation = await reader.HydrateAsync(new RiskEvaluation(tenant, intent.RiskId,
                selectedDecisionId: root), ct).ConfigureAwait(false);
            if (evaluation.SelectedDecision is not { Outcome: { } outcome } decision)
                throw new SourceFactUnavailableException("The risk decision has no visible outcome yet.");
            return (Badger.Features.NativeOperations.Models.NativeFactReference.Of(evaluation.Stream, outcome),
                decision.Canceled is null
                    ? SourceUseSettlementDisposition.IrreversibleDecision
                    : SourceUseSettlementDisposition.Canceled);
        }
    }
}
