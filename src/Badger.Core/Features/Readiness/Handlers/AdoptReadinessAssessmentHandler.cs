using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Processes;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Processes;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Readiness.Services;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Processes;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.Readiness.Aggregates;
using Badger.Features.Readiness.Commands;
namespace Badger.Features.Readiness.Handlers;

/// <summary>
///     Adopts the exact computed assessment as the latest of the program. The program must still hold the exact pending
///     adoption generation the run reserved; the recorded assessment is read from its own owner and must carry the
///     frozen run intent. The registration result carries the assessment identity and the program revision after this
///     adoption, and the pre-admission revision is never compared with the advanced program. A newer generation proves
///     this adoption superseded; a changed intent or an assessment that is not the computation of this run is permanent.
/// </summary>
sealed class AdoptReadinessAssessmentHandler(IAggregateReader reader, IAggregateExecutor executor,
    IImmutableContentStore content, ReadinessVerifier verifier, TimeProvider clock)
    : IRequestHandler<AdoptReadinessAssessment, ReceiverOutcome>
{
    const int MaximumAttempts = 4;

    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<AdoptReadinessAssessment> context,
        CancellationToken ct)
    {
        var command = context.Request;
        if (command.CommandId == Uuid.Empty || command.OperationId == Uuid.Empty || command.AssessmentId == Uuid.Empty ||
            command.ProgramId == Uuid.Empty || command.ExpectedRevision is not null)
            return SourceUseReceiverSupport.Permanent("The adoption names another operation, program or assessment.");
        var run = await verifier.VerifyRunAsync(command.RequestProof, command.Intent, command.OperationId,
            command.CommandId, ct).ConfigureAwait(false);
        if (run.Error is not null)
            return Result<ReceiverOutcome>.Failure(run.Error);
        var (intent, tenant) = (run.Intent!, run.TenantId);
        var assessment = await reader.HydrateAsync(new ReadinessAssessment(tenant, intent.ProgramId, intent.AssessmentId),
            ct).ConfigureAwait(false);
        if (command.ProgramId != intent.ProgramId || command.AssessmentId != intent.AssessmentId ||
            command.Generation != (long)intent.AdoptionGeneration || command.AdmissionGeneration != command.Generation ||
            run.Program!.Stream != command.Target || command.Source.Stream != assessment.Stream)
            return SourceUseReceiverSupport.Permanent("The adoption differs from the frozen run intent.");
        if (assessment.Recorded is not { } recorded)
            return SourceUseReceiverSupport.Transient("The computed assessment is not visible yet.");
        if (recorded.Metadata!.EventId != command.Source.EventId ||
            recorded.Metadata.AggregateVersion != command.Source.AggregateVersion || recorded.Intent != command.Intent ||
            recorded.AssessmentId != command.AssessmentId)
            return SourceUseReceiverSupport.Permanent("The source is not the computation of this run.");

        var provenance = ReadinessEffects.Child(command.CommandId, nameof(AdoptReadinessAssessment),
            command.Source.EventId, intent.Header, command.Target, clock.GetUtcNow());
        var binding = AcceptedOperationBinding.Of(provenance);
        var proofs = await ReadinessContent.WriteDeterministicAsync(content, tenant, command.CommandId,
            ReadinessContent.AdoptionProofsSchema,
            (IReadOnlyList<NativeFactReference>)[command.RequestProof, command.Source], ct)
            .ConfigureAwait(false);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var program = await reader.HydrateAsync(new ProgramReadiness(tenant, intent.ProgramId, command.CommandId, command.OperationId),
                    ct).ConfigureAwait(false);
                if (Decide(program, binding, command) is { } early)
                    return early;
                var registration = await ReadinessContent.WriteDeterministicAsync(content, tenant,
                    Uuid.CreateVersion5(command.CommandId, $"registration:{program.Revision}"),
                    ReadinessContent.RegistrationSchema,
                    new ReadinessAssessmentRegistration(command.AssessmentId, program.Revision + 1), ct)
                    .ConfigureAwait(false);
                var result = await ReadinessContent.WriteResultAsync(content, tenant, ReadinessContent.RegistrationSchema,
                    registration, ct).ConfigureAwait(false);
                var step = await executor.ExecuteAsync(new ProgramReadiness(tenant, intent.ProgramId, command.CommandId, command.OperationId),
                    fresh =>
                    {
                        if (Decide(fresh, binding, command) is { } decided)
                            return AggregateOutcome.Discard(Result<Decided>.Success(new Decided(decided)));
                        if (fresh.Revision != program.Revision)
                            return AggregateOutcome.Discard(Result<Decided>.Failure(new RequestError(
                                RequestErrorKind.Conflict, "The program readiness changed while the adoption was prepared.",
                                true)));
                        var raised = fresh.Adopt(provenance, command.Intent, command.Generation, proofs, result);
                        return raised.IsSuccess
                            ? AggregateOutcome.Commit(Result<Decided>.Success(new Decided(
                                SourceUseReceiverSupport.Applied(NativeFactReference.Of(fresh.Stream,
                                    fresh.AdoptionOf(command.AssessmentId)!)))))
                            : AggregateOutcome.Discard(Result<Decided>.Failure(raised.Error!));
                    }, context, ct).ConfigureAwait(false);
                return step.IsSuccess ? step.Value!.Outcome : Result<ReceiverOutcome>.Failure(step.Error!);
            }
            catch (EventStreamConcurrencyException) when (attempt < MaximumAttempts)
            {
                // The program readiness changed concurrently; rehydrate and decide again.
            }
        }
    }

    /// <summary>An exact replay, an adoption that already happened, or a proven newer generation.</summary>
    static Result<ReceiverOutcome>? Decide(ProgramReadiness program, AcceptedOperationBinding binding,
        AdoptReadinessAssessment command)
    {
        switch (program.Acceptance.Decide(binding))
        {
            case NativeAcceptanceDecision.Replayed:
                return SourceUseReceiverSupport.Replayed(NativeFactReference.Of(program.Stream,
                    program.Acceptance.SelectedFact!));
            case NativeAcceptanceDecision.Conflict:
                return Result<ReceiverOutcome>.Failure(AcceptedAppendResult.ConflictError);
        }

        if (program.AdoptionOf(command.AssessmentId) is not null)
            return SourceUseReceiverSupport.Permanent("The assessment was adopted by another operation.");
        if (program.AdoptionGeneration > command.AdmissionGeneration)
            return SourceUseReceiverSupport.Superseded("A newer adoption generation superseded this run.", null);
        return program.PendingAdoption is { } pending && pending.Generation == command.AdmissionGeneration &&
               pending.Operation.RootOperationId == command.OperationId
            ? default(Result<ReceiverOutcome>?)
            : SourceUseReceiverSupport.Permanent("The program no longer holds this run's pending adoption generation.");
    }

    sealed record Decided(Result<ReceiverOutcome> Outcome);
}
