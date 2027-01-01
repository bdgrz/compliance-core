using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
namespace Badger.Features.TechnologyInventory.Models;

/// <summary>A location revision as recorded in the governed tenant inventory.</summary>
public sealed record LocationView(Uuid TenantId, Uuid LocationId, long Revision,
    LocationContent Content, string SourceKind, ActorReference LastChangedBy,
    DateTimeOffset LastChangedAt);
