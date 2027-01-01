using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.TechnologyInventory.Models;
namespace Badger.Features.Examinations.Models;

sealed record DataFlowSourceContent(Uuid TenantId, Uuid DataFlowId, long Revision,
    DataFlowContent Content, ActorReference Actor, DateTimeOffset ChangedAt);
