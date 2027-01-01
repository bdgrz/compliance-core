using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Processes;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Processes;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Processes;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Content.Persistence;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessControl.Processes;

/// <summary>
///     The shared flow of the two completion receivers. The source must be the irreversible authorization, every
///     practice subject must hold its exact permanent commitment, and only then is the recorded fact appended with the
///     snapshot derived from the frozen evidence at the frozen decision instant. After the authorization this always
///     finishes forward: there is no path that skips or reverses it.
/// </summary>
sealed class EngagementCompletion(IAggregateReader reader, IAggregateExecutor executor, IImmutableContentStore content,
    TimeProvider clock, EngagementAcceptanceVerifier verifier)
{
    const int MaximumAttempts = 4;

    /// <summary>Loads the authorized operation of a completion command and proves its permanent commitments.</summary>
    public async ValueTask<LoadedOperation> PrepareAsync(NativeFactReference source,
        ImmutableContentRef intent, Uuid operationId, Uuid commandId, EventStreamAddress target, long generation,
        Uuid engagementId, long serviceEpoch, ImmutableContentRef commitmentManifest,
        EngagementIndependenceOperationKind kind, CancellationToken ct)
    {
        if (commandId == Uuid.Empty || operationId == Uuid.Empty || generation != EngagementAcceptanceEffects.Generation)
            return LoadedOperation.Failed(EngagementAcceptanceVerifier.Permanent(
                "The completion names another operation or generation."));
        var loaded = await verifier.LoadAsync(source, intent, operationId, engagementId, commandId, ct,
            OperationSource.Authorization).ConfigureAwait(false);
        if (loaded.Error is not null)
            return loaded;
        if (target != loaded.Owner!.Stream || loaded.Intent!.OperationKind != kind ||
            loaded.Intent.ServiceEpoch != (ulong)serviceEpoch)
            return LoadedOperation.Failed(EngagementAcceptanceVerifier.Permanent(
                "The completion differs from the frozen operation."));
        var tenantId = EngagementIndependenceIntent.TenantOf(loaded.Intent.Header);
        NativeFactReference[] commitments;
        try
        {
            commitments = await content.ReadJsonAsync<NativeFactReference[]>(IndependenceContent.Realm(tenantId),
                commitmentManifest, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return LoadedOperation.Failed(EngagementAcceptanceVerifier.Permanent(
                $"The commitment proofs cannot be verified: {exception.Message}"));
        }

        if (commitments.Length != loaded.Subjects!.Count)
            return LoadedOperation.Failed(EngagementAcceptanceVerifier.Permanent(
                "The proofs do not cover exactly the frozen practice subjects."));
        foreach (var subject in loaded.Subjects)
        {
            var key = EngagementAcceptanceEffects.UseKey(operationId, loaded.Owner.Stream, subject.Stream);
            var owner = await reader.HydrateAsync(new PracticeIndependenceCommitment(tenantId, subject.Kind,
                subject.SubjectId, selectedReservation: key), ct).ConfigureAwait(false);
            if (owner.CommitmentOf(key) is not { } committed)
                return LoadedOperation.Failed(EngagementAcceptanceVerifier.Transient(
                    "A permanent commitment is not visible yet; completion waits for the complete set."));
            if (!commitments.Contains(NativeFactReference.Of(owner.Stream, committed)))
                return LoadedOperation.Failed(EngagementAcceptanceVerifier.Permanent(
                    "The proofs do not name the exact permanent commitment of a practice subject."));
        }

        return loaded;
    }

    /// <summary>
    ///     Appends the completion once. <paramref name="record" /> raises the recorded fact on the fresh owner; a
    ///     replay of the exact command returns the original fact.
    /// </summary>
    public async ValueTask<Result<ReceiverOutcome>> AppendAsync(LoadedOperation loaded, Uuid commandId,
        string commandKind, NativeFactReference source, IExecutionContext context,
        Func<ServiceEngagementIndependence, OperationProvenance, Result> record, CancellationToken ct)
    {
        var (owner, operation, intent) = (loaded.Owner!, loaded.Operation!, loaded.Intent!);
        var provenance = EngagementAcceptanceEffects.Child(commandId, commandKind, source.EventId, intent,
            owner.Stream, clock.GetUtcNow());
        var binding = AcceptedOperationBinding.Of(provenance);
        var operationId = operation.RequestedOperation.Operation.RootOperationId;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var step = await executor.ExecuteAsync(new ServiceEngagementIndependence(owner.TenantId,
                    owner.EngagementId, commandId, operationId), fresh =>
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

                        if (fresh.OperationOf(operationId) is { Completed: { } existing })
                            return AggregateOutcome.Discard(Result<Step>.Success(
                                new Step(NativeFactReference.Of(fresh.Stream, existing), false)));
                        var recorded = record(fresh, provenance);
                        return recorded.IsSuccess
                            ? AggregateOutcome.Commit(Result<Step>.Success(new Step(
                                NativeFactReference.Of(fresh.Stream, fresh.Acceptance.SelectedFact!), true)))
                            : AggregateOutcome.Discard(Result<Step>.Failure(recorded.Error!));
                    }, context, ct).ConfigureAwait(false);
                if (!step.IsSuccess)
                    return Result<ReceiverOutcome>.Failure(step.Error!);
                return step.Value!.Applied
                    ? SourceUseReceiverSupport.Applied(step.Value.Fact)
                    : SourceUseReceiverSupport.Replayed(step.Value.Fact);
            }
            catch (EventStreamConcurrencyException) when (attempt < MaximumAttempts)
            {
                // A concurrent delivery won the append; rehydrate and decide again.
            }
        }
    }

    /// <summary>Reads the current accepted snapshot of an engagement owner, or null before its acceptance.</summary>
    public async Task<ServiceEngagementAcceptanceView?> ReadAcceptanceAsync(ServiceEngagementIndependence owner,
        CancellationToken ct) => owner.AcceptanceResult is { } result
        ? await IndependenceContent.ReadResultAsync<ServiceEngagementAcceptanceView>(content,
            IndependenceContent.Realm(owner.TenantId), result, ct).ConfigureAwait(false)
        : null;

    /// <summary>Reads the frozen evidence of an operation.</summary>
    public Task<EngagementAcceptanceEvidence> ReadEvidenceAsync(EngagementIndependenceIntent intent, CancellationToken ct) =>
        content.ReadJsonAsync<EngagementAcceptanceEvidence>(
            IndependenceContent.Realm(EngagementIndependenceIntent.TenantOf(intent.Header)), intent.Evidence, ct);

    /// <summary>Writes a deterministic content item so a retried completion writes the identical bytes.</summary>
    public Task<ImmutableContentRef> WriteAsync<T>(Uuid tenantId, EventStreamAddress firstOwner, Uuid operationId, string schema, T value,
        CancellationToken ct) where T : notnull =>
        content.WriteJsonAsync(IndependenceContent.Realm(tenantId), EngagementAcceptanceEffects.ContentId(firstOwner, operationId, schema), schema,
            value, ct);

    /// <summary>Writes the terminal result wrapper around a view content item.</summary>
    public Task<ImmutableContentRef> WriteResultAsync(Uuid tenantId, EventStreamAddress firstOwner, Uuid operationId, ImmutableContentRef view,
        CancellationToken ct) =>
        content.WriteJsonAsync(IndependenceContent.Realm(tenantId),
            EngagementAcceptanceEffects.ContentId(firstOwner, operationId, IndependenceContent.ResultSchema + ":" + EngagementAcceptanceEffects.ResultSchema),
            IndependenceContent.ResultSchema,
            new MutationResultContent(EngagementAcceptanceEffects.ResultSchema, new StandardResponseBody(view)), ct);

    sealed record Step(NativeFactReference Fact, bool Applied);
}
