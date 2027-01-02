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

/// <summary>Holds the risk's owner and reassessment triggers for a pending risk decision, or refuses the decision when it changed.</summary>
sealed class AuthorizeRiskGovernanceDecisionUseHandler(IAggregateReader reader, IAggregateExecutor executor,
    IImmutableContentStore content, TimeProvider clock, RiskDecisionVerifier verifier)
    : AuthorizeSourceUseHandler<RiskGovernance, AuthorizeRiskGovernanceDecisionUse>(reader, executor, content, clock)
{
    protected override RiskGovernance Open(AuthorizeRiskGovernanceDecisionUse request, Uuid selectedCommandId) =>
        new(RiskDecisionEffects.TenantOf(request.Target), request.ProgramId, request.RiskId, selectedCommandId);

    protected override ValueTask<Result<SourceUseSource>> VerifyAsync(AuthorizeRiskGovernanceDecisionUse request,
        CancellationToken ct) => verifier.AuthorizeSourceAsync(request, request.RiskId,
            nameof(AuthorizeRiskGovernanceDecisionUse), ct);

    protected override ValueTask<Result> VerifyPinnedAsync(RiskGovernance owner, SourceUseRequirement requirement,
        CancellationToken ct) => ValueTask.FromResult(IsPinned(owner, requirement)
            ? Result.Success
            : Result.Failure(RiskDecisionEffects.Permanent(
                "The risk owner or a reassessment trigger changed after the decision was requested.")));

    protected override bool IsPinned(RiskGovernance owner, SourceUseRequirement requirement) =>
        (ulong)owner.Revision == requirement.ResourceRevision;

    protected override Func<RiskGovernance, OperationProvenance, ImmutableContentRef, long, Result> GrantOperation() =>
        (RiskGovernance owner, OperationProvenance provenance, ImmutableContentRef intent, long generation) =>
            owner.AuthorizeDecisionUse(provenance, intent, generation);

    protected override ValueTask<Result<ReceiverOutcome>> RefuseAsync(AuthorizeRiskGovernanceDecisionUse request,
        SourceUseSource source, string reason, IExecutionContext context, CancellationToken ct) =>
        ValueTask.FromResult(Result<ReceiverOutcome>.Success(new ReceiverOutcome.Rejected(reason, null)));
}
