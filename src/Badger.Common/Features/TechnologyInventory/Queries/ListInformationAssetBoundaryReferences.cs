using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Applications.Models;
using Badger.Features.TechnologyInventory.Contracts;
namespace Badger.Features.TechnologyInventory.Queries;

[Discriminator("bdgrz.inventory.asset.boundary_references.list", 1)]
/// <summary>Lists current draft and current or historical approved boundary references, after source catchup.</summary>
public sealed record ListInformationAssetBoundaryReferences(Uuid TenantId, Uuid InformationAssetId,
    int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<ApplicationBoundaryReferenceView>>, ITechnologyInventoryReadRequest, ICallable;
