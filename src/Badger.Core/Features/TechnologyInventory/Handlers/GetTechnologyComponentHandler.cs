using Cntryl.Portia;
using Badger.Features.TechnologyInventory.Services;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.TechnologyInventory.Queries;
namespace Badger.Features.TechnologyInventory.Handlers;

public sealed class GetTechnologyComponentHandler(TechnologyInventoryReadConsistency consistency)
    : IRequestHandler<GetTechnologyComponent, TechnologyComponentView>
{
    public ValueTask<Result<TechnologyComponentView>> HandleAsync(IRequestContext<GetTechnologyComponent> context,
        CancellationToken ct) =>
        consistency.GetComponentAsync(context.Request.TenantId, context.Request.ComponentId,
            context.Request.MinimumRevision, ct);
}
