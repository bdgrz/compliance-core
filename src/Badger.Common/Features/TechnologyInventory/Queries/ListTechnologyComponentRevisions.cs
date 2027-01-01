using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.TechnologyInventory.Contracts;
using Badger.Features.TechnologyInventory.Models;
namespace Badger.Features.TechnologyInventory.Queries;

[Discriminator("bdgrz.inventory.component.revision.list", 1)]
public sealed record ListTechnologyComponentRevisions(Uuid TenantId, Uuid ComponentId,
    int? Limit = null, string? Cursor = null, long? MinimumRevision = null)
    : IReadOnlyRequest, IRequest<Page<TechnologyComponentView>>, ITechnologyInventoryRequest, ICallable;
