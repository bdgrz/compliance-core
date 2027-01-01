using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Processes;
using Badger.Features.Processes.Models;
using Badger.Features.Readiness.Commands;
namespace Badger.Features.Readiness.Handlers;

/// <summary>Records the pending Type I entry decision through <see cref="ReadinessDecisionCompleter" />.</summary>
sealed class CompleteTypeIEntryDecisionHandler(ReadinessDecisionCompleter completer)
    : IRequestHandler<CompleteTypeIEntryDecision, ReceiverOutcome>
{
    public ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<CompleteTypeIEntryDecision> context,
        CancellationToken ct)
    {
        var command = context.Request;
        return completer.CompleteAsync(ReadinessDecisionKind.TypeIEntry, nameof(CompleteTypeIEntryDecision),
            command.CommandId, command.Source, command.Target, command.OperationId, command.Generation, command.Intent,
            command.ProgramId, command.AssessmentId, command.PlanProofs, context, ct);
    }
}
