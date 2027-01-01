using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Applications.Contracts;

public interface IApplicationInventoryRequest : IRequestBase
{
    Uuid TenantId { get; }
}

/// <summary>
///     A read request whose handler applies restricted application visibility to every returned
///     resource. Scoped restricted-read grants may authorize these requests.
/// </summary>
public interface IRestrictedApplicationResourceReadRequest : IApplicationInventoryRequest
{
}

public interface IApplicationInventoryWriteRequest : IApplicationInventoryRequest, IClientManagementMutationRequest
{
}
