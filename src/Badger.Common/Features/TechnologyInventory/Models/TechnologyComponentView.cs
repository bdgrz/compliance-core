using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
namespace Badger.Features.TechnologyInventory.Models;

/// <summary>A component revision as recorded in the governed manual inventory.</summary>
public sealed record TechnologyComponentView(Uuid TenantId, Uuid ComponentId, long Revision,
    TechnologyComponentContent Content, string SourceKind, ActorReference LastChangedBy,
    DateTimeOffset LastChangedAt);
