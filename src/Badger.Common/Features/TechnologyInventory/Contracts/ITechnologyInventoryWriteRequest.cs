using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Exports.Commands;
using Cntryl.Portia;
namespace Badger.Features.TechnologyInventory.Contracts;

/// <summary>A governed inventory mutation, requiring both ordinary grants and the client management independence wall.</summary>
public interface ITechnologyInventoryWriteRequest : ITechnologyInventoryRequest, IClientManagementMutationRequest
{
    new Uuid TenantId { get; }
}
