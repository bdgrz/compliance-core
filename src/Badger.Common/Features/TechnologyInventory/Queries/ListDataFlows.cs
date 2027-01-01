using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.TechnologyInventory.Contracts;
using Badger.Features.TechnologyInventory.Models;
namespace Badger.Features.TechnologyInventory.Queries;

[Discriminator("bdgrz.inventory.data_flow.list", 1)]
public sealed record ListDataFlows(Uuid TenantId, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<DataFlowView>>, ITechnologyInventoryReadRequest, ICallable;
