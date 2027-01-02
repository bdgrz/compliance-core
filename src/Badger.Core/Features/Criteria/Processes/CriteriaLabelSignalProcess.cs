using System.Globalization;
using Badger.Features.Kernel.Services;
using Badger.Features.Processes.Models;
using Badger.Features.Processes.Processes;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Processes;

/// <summary>ProcessSweep definition for independently retryable criteria label signals.</summary>
public static class CriteriaLabelSignalProcess
{
    /// <summary>Creates the code-side definition to register with the process catalog.</summary>
    public static ProcessDefinition Definition() => new(CriteriaLabelSignal.ProcessName, [], true,
        [new ProcessStageDefinition("reconcile", [nameof(ReconcileCriteriaLabelSignal)], PerTarget: false)], [], CreateReceiverAsync);

    static ValueTask<IRequest<ReceiverOutcome>?> CreateReceiverAsync(ProcessStep step, IServiceProvider services,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (step.Record.Key != ProcessKey.ForRoot(CriteriaLabelSignal.ProcessName, step.Record.Source.EventId, step.Record.Source) ||
            step.Record.Episode != CriteriaLabelSignal.Episode || step.Record.Intent.Schema != CriteriaLabelSignal.Schema ||
            step.Record.Intent.ContentId != AggregateIdentity.Create("CriteriaLabelSignalIntent",
                step.Record.Source.Stream.ToString(), step.Record.Source.EventId) ||
            step.Record.Intent.MediaType != "application/octet-stream" || step.Record.Targets.Count != 1 ||
            !ulong.TryParse(step.Record.Targets[0], NumberStyles.None,
                CultureInfo.InvariantCulture, out var position))
            throw new InvalidOperationException("The criteria label signal has an invalid source position.");
        return ValueTask.FromResult<IRequest<ReceiverOutcome>?>(new ReconcileCriteriaLabelSignal(
            step.Record.Source, position, step.Record.Intent));
    }
}
