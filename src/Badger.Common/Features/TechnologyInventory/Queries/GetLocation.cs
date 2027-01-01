using Cntryl.Portia;
using Badger.Features.TechnologyInventory.Contracts;
using Badger.Features.TechnologyInventory.Models;
namespace Badger.Features.TechnologyInventory.Queries;

[Discriminator("bdgrz.inventory.location.get", 1)]
public sealed record GetLocation(Uuid TenantId, Uuid LocationId, long? MinimumRevision = null)
    : IReadOnlyRequest, IRequest<LocationView>, ITechnologyInventoryRequest, ICallable;
