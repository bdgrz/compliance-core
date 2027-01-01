using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.TechnologyInventory.Models;
using Cntryl.Portia;

namespace Badger.Features.TechnologyInventory.Contracts;

/// <summary>A complete asset snapshot carried by one named business fact.</summary>
public interface IInformationAssetFact : INativeOperationFact
{
    Uuid TenantId { get; }
    Uuid InformationAssetId { get; }
    long Revision { get; }
    InformationAssetContent Content { get; }
    ActorReference Actor { get; }
    DateTimeOffset ChangedAt { get; }
}
