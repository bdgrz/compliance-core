using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Processes;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Processes;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.Content.Persistence;
namespace Badger.Features.AccessControl.Processes;

/// <summary>
///     The shared flow of the two abort receivers. A pending acceptance or staff assignment is rejected before its
///     irreversible authorization, which fences the authorization against late delivery; after the authorization the
///     operation recovers forward and the rejection is a permanent conflict, never silently applied or dropped. No
///     permanent practice commitment can exist before the authorization, so a rejection removes no wall.
/// </summary>
sealed class EngagementRejection(IAggregateReader reader, IAggregateExecutor executor, IImmutableContentStore content,
    TimeProvider clock)
{
    const int MaximumAttempts = 4;

    /// <summary>Rejects the operation of <paramref name="operationId" /> once.</summary>
    public async ValueTask<Result<ReceiverOutcome>> RejectAsync(Uuid commandId, Uuid operationId,
        EventStreamAddress target, long generation, ImmutableContentRef failureProof,
        EngagementIndependenceOperationKind kind, string commandKind, IExecutionContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(failureProof);
        if (commandId == Uuid.Empty || operationId == Uuid.Empty || generation != EngagementAcceptanceEffects.Generation ||
            target.Area != ServiceEngagementIndependence.Area ||
            !Uuid.TryParse(target.Realm, CultureInfo.InvariantCulture, out var tenantId) ||
            !Uuid.TryParse(target.Resource, CultureInfo.InvariantCulture, out var engagementId))
            return SourceUseReceiverSupport.Permanent("The rejection names another operation, engagement or generation.");
        var owner = await reader.HydrateAsync(new ServiceEngagementIndependence(tenantId, engagementId, commandId, operationId), ct)
            .ConfigureAwait(false);
        if (owner.OperationOf(operationId) is not { } operation)
            return SourceUseReceiverSupport.Transient("The admitted operation is not visible yet.");
        if (operation.Kind != kind || operation.Intent != failureProof)
            return SourceUseReceiverSupport.Permanent("The rejection differs from the frozen operation.");
        EngagementIndependenceIntent intent;
        try
        {
            intent = await content.ReadJsonAsync<EngagementIndependenceIntent>(IndependenceContent.Realm(tenantId),
                failureProof, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return SourceUseReceiverSupport.Permanent($"The frozen operation cannot be verified: {exception.Message}");
        }

        var provenance = EngagementAcceptanceEffects.Child(commandId, commandKind, operation.Requested.Metadata.EventId,
            intent, owner.Stream, clock.GetUtcNow());
        var binding = AcceptedOperationBinding.Of(provenance);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var step = await executor.ExecuteAsync(new ServiceEngagementIndependence(tenantId, engagementId,
                    commandId, operationId), fresh =>
                    {
                        switch (fresh.Acceptance.Decide(binding))
                        {
                            case NativeAcceptanceDecision.Replayed:
                                return AggregateOutcome.Discard(Result<Step>.Success(
                                    new Step(NativeFactReference.Of(fresh.Stream, fresh.Acceptance.SelectedFact!), false)));
                            case NativeAcceptanceDecision.Conflict:
                                return AggregateOutcome.Discard(Result<Step>.Failure(AcceptedAppendResult.ConflictError));
                        }

                        if (fresh.ReplayCut.Digest != owner.ReplayCut.Digest)
                            return AggregateOutcome.Discard(Result<Step>.Failure(new RequestError(RequestErrorKind.Conflict,
                                "The engagement native prefix changed during receiver preparation; retry from its exact current cut.", true)));

                        if (fresh.OperationOf(operationId) is { Rejected: { } existing })
                            return AggregateOutcome.Discard(Result<Step>.Success(
                                new Step(NativeFactReference.Of(fresh.Stream, existing), false)));
                        var rejected = fresh.RejectOperation(provenance, kind);
                        return rejected.IsSuccess
                            ? AggregateOutcome.Commit(Result<Step>.Success(new Step(
                                NativeFactReference.Of(fresh.Stream, fresh.Acceptance.SelectedFact!), true)))
                            : AggregateOutcome.Discard(Result<Step>.Failure(rejected.Error!));
                    }, context, ct).ConfigureAwait(false);
                if (!step.IsSuccess)
                    return Result<ReceiverOutcome>.Failure(step.Error!);
                return step.Value!.Applied
                    ? SourceUseReceiverSupport.Applied(step.Value.Fact)
                    : SourceUseReceiverSupport.Replayed(step.Value.Fact);
            }
            catch (EventStreamConcurrencyException) when (attempt < MaximumAttempts)
            {
                // A concurrent delivery or authorization won the append; rehydrate and decide again.
            }
        }
    }

    sealed record Step(NativeFactReference Fact, bool Applied);
}
