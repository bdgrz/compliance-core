using Cntryl.Portia;
namespace Badger.Features.TechnologyInventory.Contracts;

public interface ITechnologyInventoryRequest : IRequestBase
{
    Uuid TenantId { get; }
}
