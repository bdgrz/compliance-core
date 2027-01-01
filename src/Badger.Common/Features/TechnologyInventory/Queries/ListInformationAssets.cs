using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.TechnologyInventory.Contracts;
using Badger.Features.TechnologyInventory.Models;
namespace Badger.Features.TechnologyInventory.Queries;

[Discriminator("bdgrz.inventory.information_asset.list", 1)]
public sealed record ListInformationAssets(Uuid TenantId, int? Limit = null,
    string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<InformationAssetView>>, ITechnologyInventoryReadRequest, ICallable;
