using Cntryl.Portia;
using Badger.Features.Content.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Processes;
using Badger.Features.Risks.Rules;
using Badger.Features.SourceUse.Handlers;
using Badger.Features.SourceUse.Models;
namespace Badger.Features.Risks.Handlers;

/// <summary>Releases the accepted control treatment of a mitigated risk once the risk decision is recorded or canceled.</summary>
sealed class SettleRiskTreatmentDecisionUseHandler(IAggregateReader reader, IAggregateExecutor executor,
    IImmutableContentStore content, TimeProvider clock, RiskDecisionVerifier verifier)
    : SettleSourceUseHandler<RiskTreatmentAssertion, SettleRiskTreatmentDecisionUse>(reader, executor, content, clock)
{
    protected override RiskTreatmentAssertion Open(SettleRiskTreatmentDecisionUse request, Uuid selectedCommandId) =>
        new(RiskDecisionEffects.TenantOf(request.Target), request.ProgramId, request.RiskId, request.ControlId,
            selectedCommandId);

    protected override ValueTask<Result<SourceUseSource>> VerifyAsync(SettleRiskTreatmentDecisionUse request,
        CancellationToken ct) => verifier.SettleSourceAsync(request, request.RiskId,
            nameof(SettleRiskTreatmentDecisionUse), ct);

    protected override Func<RiskTreatmentAssertion, OperationProvenance, ImmutableContentRef, long, Result> SettleOperation() =>
        (RiskTreatmentAssertion owner, OperationProvenance provenance, ImmutableContentRef intent, long generation) =>
            owner.SettleDecisionUse(provenance, intent, generation);
}
