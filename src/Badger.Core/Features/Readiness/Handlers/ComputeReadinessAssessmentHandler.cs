using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Processes;
using Badger.Features.Readiness.Projections;
using Badger.Features.Readiness.Rules;
using Badger.Features.Readiness.Services;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Processes;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.ControlMappings.Models;
using Badger.Features.Criteria.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.Readiness.Aggregates;
using Badger.Features.Readiness.Commands;
namespace Badger.Features.Readiness.Handlers;

/// <summary>
///     Computes the assessment of an admitted run on its own owner at the assessment's revision one. The frozen run
///     intent and its complete input snapshot are read from verified immutable content and evaluated with the rule
///     version they name; no live source is read, so a replay or a rerun after a crash produces the identical assessment.
///     An exact replay returns the original fact, a run that is not visible yet is transient, and a changed intent is a
///     permanent conflict. A run this version cannot evaluate, or whose frozen inputs are damaged, is rejected, so the
///     process ends the run instead of holding the program.
/// </summary>
sealed class ComputeReadinessAssessmentHandler(IAggregateReader reader, IAggregateExecutor executor,
    IImmutableContentStore content, ReadinessVerifier verifier, TimeProvider clock)
    : IRequestHandler<ComputeReadinessAssessment, ReceiverOutcome>
{
    const int MaximumAttempts = 4;

    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<ComputeReadinessAssessment> context,
        CancellationToken ct)
    {
        var command = context.Request;
        if (command.CommandId == Uuid.Empty || command.OperationId == Uuid.Empty || command.AssessmentId == Uuid.Empty ||
            command.ProgramId == Uuid.Empty || command.ExpectedRevision is not (null or 0))
            return SourceUseReceiverSupport.Permanent("The computation names another operation, program or assessment.");
        var run = await verifier.VerifyRunAsync(command.Source, command.Intent, command.OperationId, command.CommandId, ct)
            .ConfigureAwait(false);
        if (run.Error is not null)
            return Result<ReceiverOutcome>.Failure(run.Error);
        var (intent, tenant) = (run.Intent!, run.TenantId);
        var assessment = new ReadinessAssessment(tenant, intent.ProgramId, intent.AssessmentId, command.CommandId);
        if (command.ProgramId != intent.ProgramId || command.AssessmentId != intent.AssessmentId ||
            command.Generation != (long)intent.AdoptionGeneration || command.Target != assessment.Stream)
            return SourceUseReceiverSupport.Permanent("The computation differs from the frozen run intent.");
        var provenance = ReadinessEffects.Child(command.CommandId, nameof(ComputeReadinessAssessment),
            command.Source.EventId, intent.Header, assessment.Stream, clock.GetUtcNow());
        var binding = AcceptedOperationBinding.Of(provenance);
        var existing = await reader.HydrateAsync(assessment, ct).ConfigureAwait(false);
        if (Decide(existing, binding) is { } computed)
            return computed;
        if (intent.RuleVersion != ReadinessRules.Version)
            return Rejected(
                "The frozen run names rules this version cannot evaluate; it never re-evaluates under other rules.");

        ReadinessEvaluation evaluation;
        try
        {
            evaluation = await EvaluateAsync(tenant, intent, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentUnavailableException exception)
        {
            return SourceUseReceiverSupport.Transient(
                $"The frozen run inputs cannot be verified yet: {exception.Message}");
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Rejected($"The frozen run inputs cannot be verified: {exception.Message}");
        }

        var inputs = await ReadinessContent.WriteDeterministicAsync(content, tenant, command.CommandId,
            ReadinessContent.InputsSchema, evaluation.Inputs, ct).ConfigureAwait(false);
        var findings = await ReadinessContent.WriteDeterministicAsync(content, tenant, command.CommandId,
            ReadinessContent.FindingsSchema, evaluation.Findings, ct).ConfigureAwait(false);
        var gaps = await ReadinessContent.WriteDeterministicAsync(content, tenant, command.CommandId,
            ReadinessContent.GapsSchema, evaluation.Gaps, ct).ConfigureAwait(false);
        var scopes = await ReadinessContent.WriteDeterministicAsync(content, tenant, command.CommandId,
            ReadinessContent.AccessReviewScopesSchema, evaluation.AccessReviewScopes, ct).ConfigureAwait(false);
        var snapshot = await ReadinessContent.ReadAsync<ReadinessInputSnapshot>(content, tenant, intent.Inputs, ct)
            .ConfigureAwait(false);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var current = await reader.HydrateAsync(new ReadinessAssessment(tenant, intent.ProgramId,
                    intent.AssessmentId, command.CommandId), ct).ConfigureAwait(false);
                if (Decide(current, binding) is { } early)
                    return early;
                var step = await executor.ExecuteAsync(new ReadinessAssessment(tenant, intent.ProgramId,
                    intent.AssessmentId, command.CommandId), fresh =>
                    {
                        if (Decide(fresh, binding) is { } decided)
                            return AggregateOutcome.Discard(Result<Decided>.Success(new Decided(decided)));
                        var raised = fresh.Record(provenance, intent.RuleVersion, snapshot.AsOf, snapshot.EditionId,
                            evaluation.InputFingerprint, inputs, findings, gaps, scopes, intent.RunnerMemberId,
                            intent.Header.OriginalActor, intent.Header.AcceptedAt, command.Intent);
                        return raised.IsSuccess
                            ? AggregateOutcome.Commit(Result<Decided>.Success(new Decided(
                                SourceUseReceiverSupport.Applied(NativeFactReference.Of(fresh.Stream, fresh.Recorded!)))))
                            : AggregateOutcome.Discard(Result<Decided>.Failure(raised.Error!));
                    }, context, ct).ConfigureAwait(false);
                return step.IsSuccess ? step.Value!.Outcome : Result<ReceiverOutcome>.Failure(step.Error!);
            }
            catch (EventStreamConcurrencyException) when (attempt < MaximumAttempts)
            {
                // The assessment changed concurrently; rehydrate and decide again.
            }
        }
    }

    async ValueTask<ReadinessEvaluation> EvaluateAsync(Uuid tenant, ReadinessRunIntent intent, CancellationToken ct)
    {
        var snapshot = await ReadinessContent.ReadAsync<ReadinessInputSnapshot>(content, tenant, intent.Inputs, ct)
            .ConfigureAwait(false);
        if (snapshot.ProgramId != intent.ProgramId || snapshot.AsOf != intent.AsOf)
            throw new ImmutableContentIntegrityException("The input snapshot is not the one this run froze.");
        var criteria = await ReadinessContent.ReadAsync<IReadOnlyList<Criteria.Models.Criterion>>(content, tenant,
            snapshot.Criteria, ct).ConfigureAwait(false);
        var mappings = await ReadinessContent.ReadAsync<IReadOnlyList<ControlMappings.Models.ControlCriterionMappingView>>(
            content, tenant, snapshot.Mappings, ct).ConfigureAwait(false);
        var effective = await ReadinessContent.ReadAsync<IReadOnlyList<ReadinessEffectiveControl>>(content, tenant,
            snapshot.EffectiveControls, ct).ConfigureAwait(false);
        var sources = await ReadinessContent.ReadAsync<ReadinessSourceSet>(content, tenant, snapshot.Sources, ct)
            .ConfigureAwait(false);
        var catalogEdition = snapshot.CatalogEdition is { } reference
            ? await ReadinessContent.ReadAsync<Criteria.Models.CriteriaCatalogEdition>(content, tenant, reference, ct)
                .ConfigureAwait(false)
            : null;
        var controls = effective.ToDictionary(static item => item.ControlId, static item => item.Version);
        return ReadinessRules.Evaluate(intent.ProgramId, snapshot.AsOf, snapshot.EditionId, criteria, mappings,
            controls, sources, catalogEdition);
    }

    static Result<ReceiverOutcome> Rejected(string reason) =>
        Result<ReceiverOutcome>.Success(new ReceiverOutcome.Rejected(reason, null));

    /// <summary>An exact replay of this receiver command, or the permanent conflict of an assessment computed otherwise.</summary>
    static Result<ReceiverOutcome>? Decide(ReadinessAssessment assessment, AcceptedOperationBinding binding)
    {
        switch (assessment.Acceptance.Decide(binding))
        {
            case NativeAcceptanceDecision.Replayed:
                return SourceUseReceiverSupport.Replayed(NativeFactReference.Of(assessment.Stream,
                    assessment.Acceptance.SelectedFact!));
            case NativeAcceptanceDecision.Conflict:
                return Result<ReceiverOutcome>.Failure(AcceptedAppendResult.ConflictError);
        }

        return assessment.IsRecorded
            ? SourceUseReceiverSupport.Permanent("The readiness assessment was already computed by another operation.")
            : default(Result<ReceiverOutcome>?);
    }

    sealed record Decided(Result<ReceiverOutcome> Outcome);
}
