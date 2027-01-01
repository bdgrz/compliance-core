using Cntryl.Portia;
using Badger.Features.TechnologyInventory.Contracts;
using Badger.Features.TechnologyInventory.Models;
namespace Badger.Features.TechnologyInventory.Queries;

[Discriminator("bdgrz.inventory.information_asset.get", 1)]
public sealed record GetInformationAsset(Uuid TenantId, Uuid InformationAssetId,
    long? MinimumRevision = null)
    : IReadOnlyRequest, IRequest<InformationAssetView>, ITechnologyInventoryReadRequest, ICallable;
