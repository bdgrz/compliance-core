using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.TechnologyInventory.Contracts;
using Badger.Features.TechnologyInventory.Models;
namespace Badger.Features.TechnologyInventory.Queries;

[Discriminator("bdgrz.inventory.operational_process.revision.list", 1)]
public sealed record ListOperationalProcessRevisions(Uuid TenantId, Uuid OperationalProcessId, int? Limit = null,
    string? Cursor = null, long? MinimumRevision = null)
    : IReadOnlyRequest, IRequest<Page<OperationalProcessView>>, ITechnologyInventoryRequest, ICallable;
