using Cntryl.Portia;
using Badger.Features.TechnologyInventory.Processes;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.TechnologyInventory.Queries;
namespace Badger.Features.TechnologyInventory.Handlers;

public sealed class GetOperationalProcessHandler(InventoryRegisterReadConsistency consistency)
    : IRequestHandler<GetOperationalProcess, OperationalProcessView>
{
    public ValueTask<Result<OperationalProcessView>> HandleAsync(IRequestContext<GetOperationalProcess> context,
        CancellationToken ct) =>
        consistency.GetOperationalProcessAsync(context.Request.TenantId, context.Request.OperationalProcessId,
            context.Request.MinimumRevision, ct);
}
