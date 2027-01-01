using Cntryl.Portia;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Work.Models;
using Badger.Features.AuditPackages.Aggregates;
using Badger.Features.AuditPackages.Events;
using Badger.Features.AuditPackages.Processes;
namespace Badger.Features.AuditPackages.Reactors;
/// <summary>Durably starts the accepted package process before the source checkpoint can advance.</summary>
sealed partial class AuditPackageBuildProcessReactor(ProcessRootReaction process)
    : IReactor,
        IReactorHandler<AuditPackageBuildRequested>
{
    public const string WorkloadName = "AuditPackageBuildProcessV1";
    public async ValueTask<Result> HandleAsync(IReactorContext<AuditPackageBuildRequested> context, CancellationToken ct)
    {
        _ = await process.StartAsync(AuditPackageBuildProcess.Name, context, context.Trigger.Change, [context.Source.Stream.ToString()],
            $"reactor:{WorkloadName}", ct).ConfigureAwait(false);
        return Result.Success;
    }
}
