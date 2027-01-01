using Cntryl.Portia;
using Badger.Features.Exports.Commands;
namespace Badger.Features.AccessControl.Contracts;

/// <summary>Client-owned service and evaluation records requiring explicit client administration grants.</summary>
public interface IIndependenceAdministrationRequest : IRequestBase
{
    Uuid TenantId { get; }
}
