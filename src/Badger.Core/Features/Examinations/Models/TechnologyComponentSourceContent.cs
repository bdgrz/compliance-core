using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.TechnologyInventory.Models;
namespace Badger.Features.Examinations.Models;

sealed record TechnologyComponentSourceContent(Uuid TenantId, Uuid ComponentId, long Revision,
    TechnologyComponentContent Content, ActorReference Actor, DateTimeOffset ChangedAt);
