using Cntryl.Portia;
using Badger.Features.TechnologyInventory.Contracts;
using Badger.Features.TechnologyInventory.Models;
namespace Badger.Features.TechnologyInventory.Queries;

[Discriminator("bdgrz.inventory.component.get", 1)]
public sealed record GetTechnologyComponent(Uuid TenantId, Uuid ComponentId,
    long? MinimumRevision = null)
    : IReadOnlyRequest, IRequest<TechnologyComponentView>, ITechnologyInventoryRequest, ICallable;
