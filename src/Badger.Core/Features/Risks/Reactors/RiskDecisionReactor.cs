using Cntryl.Portia;
using Badger.Features.Processes.Processes;
using Badger.Features.Risks.Events;
using Badger.Features.Risks.Processes;
namespace Badger.Features.Risks.Reactors;

/// <summary>
///     Starts <c>RiskDecisionProcess</c> from a committed decision request. The process record exists before the source
///     checkpoint advances; the sweep resumes it if this reactor stops.
/// </summary>
sealed partial class RiskDecisionReactor(ProcessRootReaction process)
    : IReactor,
        IReactorHandler<RiskDecisionRequested>
{
    public const string WorkloadName = "RiskDecisionV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<RiskDecisionRequested> context, CancellationToken ct)
    {
        _ = await process.StartAsync(RiskDecisionEffects.ProcessName, context, context.Trigger.Intent, [],
            $"reactor:{WorkloadName}", ct).ConfigureAwait(false);
        return Result.Success;
    }
}
