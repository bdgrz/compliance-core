using Cntryl.Portia;
using Badger.Features.TechnologyInventory.Processes;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.TechnologyInventory.Queries;
namespace Badger.Features.TechnologyInventory.Handlers;

public sealed class GetLocationHandler(InventoryRegisterReadConsistency consistency)
    : IRequestHandler<GetLocation, LocationView>
{
    public ValueTask<Result<LocationView>> HandleAsync(IRequestContext<GetLocation> context,
        CancellationToken ct) =>
        consistency.GetLocationAsync(context.Request.TenantId, context.Request.LocationId,
            context.Request.MinimumRevision, ct);
}
