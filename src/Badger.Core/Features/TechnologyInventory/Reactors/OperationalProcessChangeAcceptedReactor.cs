using Cntryl.Portia;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.TechnologyInventory.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.TechnologyInventory.Events;
namespace Badger.Features.TechnologyInventory.Reactors;
/// <summary>Starts the operational process name-change process from each accepted operational process change.</summary>
public sealed partial class OperationalProcessChangeAcceptedReactor(NamedRecordReactions reactions)
    : IReactor,
      IReactorHandler<OperationalProcessChangeAccepted>
{
    /// <inheritdoc/>
    public async ValueTask<Result> HandleAsync(IReactorContext<OperationalProcessChangeAccepted> context, CancellationToken ct)
    {
        await reactions.StartAsync(OperationalProcessNames.Descriptor, context, context.Trigger, "OperationalProcessChangeAcceptedReactor", ct);
        return Result.Success;
    }
}
