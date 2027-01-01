using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.TechnologyInventory.Models;
namespace Badger.Features.Examinations.Models;

sealed record InformationAssetSourceContent(Uuid TenantId, Uuid InformationAssetId, long Revision,
    InformationAssetContent Content, ActorReference Actor, DateTimeOffset ChangedAt);
