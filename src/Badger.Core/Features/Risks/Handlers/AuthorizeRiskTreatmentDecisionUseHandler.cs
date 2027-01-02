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

/// <summary>Holds the accepted control treatment of a mitigated risk for a pending risk decision, or refuses the decision when it changed.</summary>
sealed class AuthorizeRiskTreatmentDecisionUseHandler(IAggregateReader reader, IAggregateExecutor executor,
    IImmutableContentStore content, TimeProvider clock, RiskDecisionVerifier verifier)
    : AuthorizeSourceUseHandler<RiskTreatmentAssertion, AuthorizeRiskTreatmentDecisionUse>(reader, executor, content, clock)
{
    protected override RiskTreatmentAssertion Open(AuthorizeRiskTreatmentDecisionUse request, Uuid selectedCommandId) =>
        new(RiskDecisionEffects.TenantOf(request.Target), request.ProgramId, request.RiskId, request.ControlId,
            selectedCommandId);

    protected override ValueTask<Result<SourceUseSource>> VerifyAsync(AuthorizeRiskTreatmentDecisionUse request,
        CancellationToken ct) => verifier.AuthorizeSourceAsync(request, request.RiskId,
            nameof(AuthorizeRiskTreatmentDecisionUse), ct);

    protected override ValueTask<Result> VerifyPinnedAsync(RiskTreatmentAssertion owner, SourceUseRequirement requirement,
        CancellationToken ct) => ValueTask.FromResult(IsPinned(owner, requirement)
            ? Result.Success
            : Result.Failure(RiskDecisionEffects.Permanent(
                "The accepted control treatment changed after the decision was requested.")));

    protected override bool IsPinned(RiskTreatmentAssertion owner, SourceUseRequirement requirement) =>
        owner.Accepted is { Reviewed: { } reviewed } &&
        reviewed.Metadata.EventId == requirement.ContentEvent.EventId;

    protected override Func<RiskTreatmentAssertion, OperationProvenance, ImmutableContentRef, long, Result> GrantOperation() =>
        (RiskTreatmentAssertion owner, OperationProvenance provenance, ImmutableContentRef intent, long generation) =>
            owner.AuthorizeDecisionUse(provenance, intent, generation);

    protected override ValueTask<Result<ReceiverOutcome>> RefuseAsync(AuthorizeRiskTreatmentDecisionUse request,
        SourceUseSource source, string reason, IExecutionContext context, CancellationToken ct) =>
        ValueTask.FromResult(Result<ReceiverOutcome>.Success(new ReceiverOutcome.Rejected(reason, null)));
}
