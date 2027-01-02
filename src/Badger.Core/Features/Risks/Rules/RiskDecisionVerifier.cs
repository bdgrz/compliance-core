using Cntryl.Portia;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Proofs.Models;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Processes;
using Badger.Features.SourceUse.Contracts;
using Badger.Features.SourceUse.Models;
namespace Badger.Features.Risks.Rules;

/// <summary>
///     Verifies the source a risk decision receiver names: the request or its outcome is found on the risk evaluation
///     and the frozen intent is read from immutable content, so nothing the caller states is trusted.
/// </summary>
sealed class RiskDecisionVerifier(IAggregateReader reader, IImmutableContentStore content)
{
    /// <summary>
    ///     Loads the decision a receiver names. <paramref name="terminal" /> states that the source must be the recorded
    ///     or canceling fact instead of the request.
    /// </summary>
    public async ValueTask<LoadedRiskDecision> LoadAsync(NativeFactReference source, ImmutableContentRef intentReference,
        Uuid riskId, Uuid decisionId, bool terminal, CancellationToken ct)
    {
        if (decisionId == Uuid.Empty || !Uuid.TryParse(source.Stream.Realm, out var tenant) || tenant == Uuid.Empty)
            return LoadedRiskDecision.Failed(RiskDecisionEffects.Permanent("The receiver names another risk decision."));
        var owner = await reader.HydrateAsync(new RiskEvaluation(tenant, riskId, selectedDecisionId: decisionId), ct)
            .ConfigureAwait(false);
        if (source.Stream != owner.Stream)
            return LoadedRiskDecision.Failed(RiskDecisionEffects.Permanent("The source is on another risk evaluation."));
        if (owner.SelectedDecision is not { } decision)
            return LoadedRiskDecision.Failed(RiskDecisionEffects.Transient("The requested risk decision is not visible yet."));
        var expected = terminal ? decision.Outcome : decision.Requested;
        if (expected is null)
            return LoadedRiskDecision.Failed(RiskDecisionEffects.Transient("The risk decision has no outcome yet."));
        if (source != NativeFactReference.Of(owner.Stream, expected) || decision.Requested.Intent != intentReference)
            return LoadedRiskDecision.Failed(RiskDecisionEffects.Permanent("The source is another fact or intent of this risk decision."));
        try
        {
            var intent = await NativeContent.ReadAsync<RiskDecisionIntent>(content, tenant, intentReference, ct)
                .ConfigureAwait(false);
            var requirements = await content.ReadSelectionAsync<SourceUseRequirement>(NativeContent.Realm(tenant),
                intent.RequiredSourceUses, ct).ConfigureAwait(false);
            return new LoadedRiskDecision(owner, decision, intent, requirements, null);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return LoadedRiskDecision.Failed(new RequestError(RequestErrorKind.Conflict,
                $"The frozen risk decision cannot be verified: {exception.Message}",
                exception is ImmutableContentUnavailableException));
        }
    }

    /// <summary>The verified source of an acquire receiver; a decision that already ended makes it moot.</summary>
    public async ValueTask<Result<SourceUseSource>> AuthorizeSourceAsync(ISourceUseAuthorization request, Uuid riskId,
        string commandKind, CancellationToken ct)
    {
        var loaded = await LoadAsync(request.Source, request.Intent, riskId, request.OperationId, false, ct)
            .ConfigureAwait(false);
        if (loaded.Error is not null)
            return Result<SourceUseSource>.Failure(loaded.Error);
        var requirement = loaded.Requirements!.SingleOrDefault(item => item.SourceOwner == request.Target);
        if (requirement is null || request.Generation != RiskDecisionEffects.Generation ||
            requirement.ContentEvent.EventId != request.SourceContentEventId ||
            requirement.ResourceRevision != request.ExpectedContentRevision)
            return Result<SourceUseSource>.Failure(RiskDecisionEffects.Permanent(
                "The authorization differs from the frozen source use requirement."));
        var decision = loaded.Decision!;
        return Result<SourceUseSource>.Success(new SourceUseSource(loaded.Intent!.Header, request.Intent,
            RiskDecisionEffects.UseKey(request.OperationId, loaded.Owner!.Stream, request.Target), requirement, commandKind,
            null, decision.Outcome is null ? null : "The risk decision already ended.")
        {
            RequiresAbort = decision.Canceled is not null,
        });
    }

    /// <summary>The verified outcome of a settle receiver and the disposition it requires.</summary>
    public async ValueTask<Result<SourceUseSource>> SettleSourceAsync(ISourceUseSettlement request, Uuid riskId,
        string commandKind, CancellationToken ct)
    {
        var loaded = await LoadAsync(request.Source, request.Intent, riskId, request.OperationId, true, ct)
            .ConfigureAwait(false);
        if (loaded.Error is not null)
            return Result<SourceUseSource>.Failure(loaded.Error);
        var requirement = loaded.Requirements!.SingleOrDefault(item => item.SourceOwner == request.Target);
        return requirement is null || request.Generation != RiskDecisionEffects.Generation
            ? Result<SourceUseSource>.Failure(RiskDecisionEffects.Permanent(
                "The settlement differs from the frozen source use requirement."))
            : Result<SourceUseSource>.Success(new SourceUseSource(loaded.Intent!.Header, request.Intent,
                RiskDecisionEffects.UseKey(request.OperationId, loaded.Owner!.Stream, request.Target), requirement,
                commandKind, loaded.Decision!.Canceled is null
                    ? SourceUseSettlementDisposition.IrreversibleDecision
                    : SourceUseSettlementDisposition.Canceled, null));
    }
}
