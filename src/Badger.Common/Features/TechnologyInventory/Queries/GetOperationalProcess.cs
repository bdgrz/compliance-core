using Cntryl.Portia;
using Badger.Features.TechnologyInventory.Contracts;
using Badger.Features.TechnologyInventory.Models;
namespace Badger.Features.TechnologyInventory.Queries;

[Discriminator("bdgrz.inventory.operational_process.get", 1)]
public sealed record GetOperationalProcess(Uuid TenantId, Uuid OperationalProcessId, long? MinimumRevision = null)
    : IReadOnlyRequest, IRequest<OperationalProcessView>, ITechnologyInventoryRequest, ICallable;
