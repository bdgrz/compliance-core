using Cntryl.Portia;

namespace Badger.Features.TechnologyInventory.Contracts;

public interface IInformationAssetChange : ITechnologyInventoryWriteRequest, IIdentifiedRequest
{
    Uuid CommandId { get; }
    Uuid InformationAssetId { get; }
    long ExpectedRevision { get; }
}
