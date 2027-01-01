using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
namespace Badger.Features.TechnologyInventory.Models;

/// <summary>A operational process revision as recorded in the governed tenant inventory.</summary>
public sealed record OperationalProcessView(Uuid TenantId, Uuid OperationalProcessId, long Revision,
    OperationalProcessContent Content, string SourceKind, ActorReference LastChangedBy,
    DateTimeOffset LastChangedAt);
