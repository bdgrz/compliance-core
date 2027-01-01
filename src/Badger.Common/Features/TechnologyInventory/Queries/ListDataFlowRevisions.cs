using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.TechnologyInventory.Contracts;
using Badger.Features.TechnologyInventory.Models;
namespace Badger.Features.TechnologyInventory.Queries;

[Discriminator("bdgrz.inventory.data_flow.revision.list", 1)]
public sealed record ListDataFlowRevisions(Uuid TenantId, Uuid DataFlowId, int? Limit = null,
    string? Cursor = null, long? MinimumRevision = null)
    : IReadOnlyRequest, IRequest<Page<DataFlowView>>, ITechnologyInventoryReadRequest, ICallable;
