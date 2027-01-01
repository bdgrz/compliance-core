using Cntryl.Portia;
using Badger.Features.TechnologyInventory.Contracts;
using Badger.Features.TechnologyInventory.Models;
namespace Badger.Features.TechnologyInventory.Queries;

[Discriminator("bdgrz.inventory.data_flow.get", 1)]
public sealed record GetDataFlow(Uuid TenantId, Uuid DataFlowId, long? MinimumRevision = null)
    : IReadOnlyRequest, IRequest<DataFlowView>, ITechnologyInventoryReadRequest, ICallable;
