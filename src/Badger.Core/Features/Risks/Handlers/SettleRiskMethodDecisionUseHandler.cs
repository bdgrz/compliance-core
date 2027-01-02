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

/// <summary>Releases the program's current risk method version once the risk decision is recorded or canceled.</summary>
sealed class SettleRiskMethodDecisionUseHandler(IAggregateReader reader, IAggregateExecutor executor,
    IImmutableContentStore content, TimeProvider clock, RiskDecisionVerifier verifier)
    : SettleSourceUseHandler<RiskMethod, SettleRiskMethodDecisionUse>(reader, executor, content, clock)
{
    protected override RiskMethod Open(SettleRiskMethodDecisionUse request, Uuid selectedCommandId) =>
        new(RiskDecisionEffects.TenantOf(request.Target), request.ProgramId, selectedCommandId);

    protected override ValueTask<Result<SourceUseSource>> VerifyAsync(SettleRiskMethodDecisionUse request,
        CancellationToken ct) => verifier.SettleSourceAsync(request, request.RiskId,
            nameof(SettleRiskMethodDecisionUse), ct);

    protected override Func<RiskMethod, OperationProvenance, ImmutableContentRef, long, Result> SettleOperation() =>
        (RiskMethod owner, OperationProvenance provenance, ImmutableContentRef intent, long generation) =>
            owner.SettleDecisionUse(provenance, intent, generation);
}
