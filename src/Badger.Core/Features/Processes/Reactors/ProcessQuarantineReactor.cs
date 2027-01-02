using Badger.Features.Processes.Events;
using Badger.Features.Processes.Models;
using Badger.Features.Processes.Processes;

namespace Badger.Features.Processes.Reactors;

/// <summary>Releases a process from the quarantine an operator resolved; the sweep then continues it.</summary>
public sealed partial class ProcessQuarantineReactor(ProcessDriver driver) : IReactor,
    IReactorHandler<ProcessQuarantineResolved>
{
    public const string WorkloadName = "ProcessQuarantineV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<ProcessQuarantineResolved> context, CancellationToken ct)
    {
        var resolved = context.Trigger;
        try
        {
            await driver.ResolveQuarantineAsync(new ProcessKey(resolved.ProcessKind, resolved.Realm,
                resolved.RootOperationId, resolved.SourceId), resolved.QuarantinedVersion,
                resolved.Resolution == ProcessQuarantineResolutions.Abort, ct).ConfigureAwait(false);
            return Result.Success;
        }
        catch (ProcessConcurrencyException exception)
        {
            return Result.Failure(new RequestError(RequestErrorKind.Conflict, exception.Message, true));
        }
    }
}
