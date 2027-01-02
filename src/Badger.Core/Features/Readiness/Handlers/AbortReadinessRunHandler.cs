using Cntryl.Portia;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Readiness.Aggregates;
using Badger.Features.Readiness.Commands;
using Badger.Features.Readiness.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceUse.Processes;
namespace Badger.Features.Readiness.Handlers;

/// <summary>
///     Records that the exact pending run failed, which releases its adoption generation and fences a delayed adoption.
///     An exact replay returns the original fact, and a run that was already adopted or already failed is a terminal
///     no-op. A run that is not visible yet is transient.
/// </summary>
sealed class AbortReadinessRunHandler(IAggregateReader reader, IAggregateExecutor executor, ReadinessVerifier verifier,
    TimeProvider clock) : IRequestHandler<AbortReadinessRun, ReceiverOutcome>
{
    const int MaximumAttempts = 4;

    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<AbortReadinessRun> context,
        CancellationToken ct)
    {
        var command = context.Request;
        if (command.CommandId == Uuid.Empty || command.OperationId == Uuid.Empty || command.ProgramId == Uuid.Empty ||
            string.IsNullOrWhiteSpace(command.Reason))
            return SourceUseReceiverSupport.Permanent("The abort needs its operation, program and reason.");
        var run = await verifier.VerifyRunAsync(command.Source, command.Intent, command.OperationId, command.CommandId, ct)
            .ConfigureAwait(false);
        if (run.Error is not null)
            return Result<ReceiverOutcome>.Failure(run.Error);
        var (intent, tenant) = (run.Intent!, run.TenantId);
        if (command.ProgramId != intent.ProgramId || command.Generation != (long)intent.AdoptionGeneration ||
            command.Target != run.Program!.Stream)
            return SourceUseReceiverSupport.Permanent("The abort differs from the frozen run intent.");
        var provenance = ReadinessEffects.Child(command.CommandId, nameof(AbortReadinessRun), command.Source.EventId,
            intent.Header, command.Target, clock.GetUtcNow());
        var binding = AcceptedOperationBinding.Of(provenance);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var program = await reader.HydrateAsync(new ProgramReadiness(tenant, intent.ProgramId, command.CommandId,
                    command.OperationId), ct).ConfigureAwait(false);
                if (Decide(program, binding, command) is { } early)
                    return early;
                var step = await executor.ExecuteAsync(new ProgramReadiness(tenant, intent.ProgramId, command.CommandId,
                    command.OperationId), fresh =>
                    {
                        if (Decide(fresh, binding, command) is { } decided)
                            return AggregateOutcome.Discard(Result<Decided>.Success(new Decided(decided)));
                        var raised = fresh.FailRun(provenance, command.Intent, command.Generation, command.Reason);
                        return raised.IsSuccess
                            ? AggregateOutcome.Commit(Result<Decided>.Success(new Decided(
                                SourceUseReceiverSupport.Applied(NativeFactReference.Of(fresh.Stream, fresh.Latest!)))))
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

    static Result<ReceiverOutcome>? Decide(ProgramReadiness program, AcceptedOperationBinding binding,
        AbortReadinessRun command)
    {
        switch (program.Acceptance.Decide(binding))
        {
            case NativeAcceptanceDecision.Replayed:
                return SourceUseReceiverSupport.Replayed(NativeFactReference.Of(program.Stream,
                    program.Acceptance.SelectedFact!));
            case NativeAcceptanceDecision.Conflict:
                return Result<ReceiverOutcome>.Failure(AcceptedAppendResult.ConflictError);
        }

        return program.PendingAdoption?.Operation.RootOperationId == command.OperationId
            ? default(Result<ReceiverOutcome>?)
            : SourceUseReceiverSupport.Superseded("The run already ended.", null);
    }

    sealed record Decided(Result<ReceiverOutcome> Outcome);
}
