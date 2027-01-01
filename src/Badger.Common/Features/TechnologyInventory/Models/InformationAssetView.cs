using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
namespace Badger.Features.TechnologyInventory.Models;

/// <summary>An information asset revision as recorded in the governed manual inventory.</summary>
public sealed record InformationAssetView(Uuid TenantId, Uuid InformationAssetId,
    long Revision, InformationAssetContent Content, string SourceKind,
    ActorReference LastChangedBy, DateTimeOffset LastChangedAt);
