using Cntryl.Portia;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.TechnologyInventory.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.TechnologyInventory.Events;
namespace Badger.Features.TechnologyInventory.Reactors;
/// <summary>Starts the location name-change process from each accepted location change.</summary>
public sealed partial class LocationChangeAcceptedReactor(NamedRecordReactions reactions)
    : IReactor,
      IReactorHandler<LocationChangeAccepted>
{
    /// <inheritdoc/>
    public async ValueTask<Result> HandleAsync(IReactorContext<LocationChangeAccepted> context, CancellationToken ct)
    {
        await reactions.StartAsync(LocationNames.Descriptor, context, context.Trigger, "LocationChangeAcceptedReactor", ct);
        return Result.Success;
    }
}
