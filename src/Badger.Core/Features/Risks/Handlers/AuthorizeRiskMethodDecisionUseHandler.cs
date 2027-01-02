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

/// <summary>Holds the program's current risk method version for a pending risk decision, or refuses the decision when it changed.</summary>
sealed class AuthorizeRiskMethodDecisionUseHandler(IAggregateReader reader, IAggregateExecutor executor,
    IImmutableContentStore content, TimeProvider clock, RiskDecisionVerifier verifier)
    : AuthorizeSourceUseHandler<RiskMethod, AuthorizeRiskMethodDecisionUse>(reader, executor, content, clock)
{
    protected override RiskMethod Open(AuthorizeRiskMethodDecisionUse request, Uuid selectedCommandId) =>
        new(RiskDecisionEffects.TenantOf(request.Target), request.ProgramId, selectedCommandId);

    protected override ValueTask<Result<SourceUseSource>> VerifyAsync(AuthorizeRiskMethodDecisionUse request,
        CancellationToken ct) => verifier.AuthorizeSourceAsync(request, request.RiskId,
            nameof(AuthorizeRiskMethodDecisionUse), ct);

    protected override ValueTask<Result> VerifyPinnedAsync(RiskMethod owner, SourceUseRequirement requirement,
        CancellationToken ct) => ValueTask.FromResult(IsPinned(owner, requirement)
            ? Result.Success
            : Result.Failure(RiskDecisionEffects.Permanent(
                "The risk method changed after the decision was requested.")));

    protected override bool IsPinned(RiskMethod owner, SourceUseRequirement requirement) =>
        owner.Latest is { } latest && latest.Metadata.EventId == requirement.ContentEvent.EventId &&
        (ulong)owner.PublishedVersion == requirement.ResourceRevision;

    protected override Func<RiskMethod, OperationProvenance, ImmutableContentRef, long, Result> GrantOperation() =>
        (RiskMethod owner, OperationProvenance provenance, ImmutableContentRef intent, long generation) =>
            owner.AuthorizeDecisionUse(provenance, intent, generation);

    protected override ValueTask<Result<ReceiverOutcome>> RefuseAsync(AuthorizeRiskMethodDecisionUse request,
        SourceUseSource source, string reason, IExecutionContext context, CancellationToken ct) =>
        ValueTask.FromResult(Result<ReceiverOutcome>.Success(new ReceiverOutcome.Rejected(reason, null)));
}
