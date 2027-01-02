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

/// <summary>Releases the risk's owner and reassessment triggers once the risk decision is recorded or canceled.</summary>
sealed class SettleRiskGovernanceDecisionUseHandler(IAggregateReader reader, IAggregateExecutor executor,
    IImmutableContentStore content, TimeProvider clock, RiskDecisionVerifier verifier)
    : SettleSourceUseHandler<RiskGovernance, SettleRiskGovernanceDecisionUse>(reader, executor, content, clock)
{
    protected override RiskGovernance Open(SettleRiskGovernanceDecisionUse request, Uuid selectedCommandId) =>
        new(RiskDecisionEffects.TenantOf(request.Target), request.ProgramId, request.RiskId, selectedCommandId);

    protected override ValueTask<Result<SourceUseSource>> VerifyAsync(SettleRiskGovernanceDecisionUse request,
        CancellationToken ct) => verifier.SettleSourceAsync(request, request.RiskId,
            nameof(SettleRiskGovernanceDecisionUse), ct);

    protected override Func<RiskGovernance, OperationProvenance, ImmutableContentRef, long, Result> SettleOperation() =>
        (RiskGovernance owner, OperationProvenance provenance, ImmutableContentRef intent, long generation) =>
            owner.SettleDecisionUse(provenance, intent, generation);
}
