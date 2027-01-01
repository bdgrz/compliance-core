using Cntryl.Portia;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Tenants.Contracts;
namespace Badger.Features.Tenants.Commands;

[Discriminator("bdgrz.tenant.reactivate", 3)]
public sealed record ReactivateTenant(Uuid CommandId, Uuid TenantId, string Reason)
    : IRequest<UnitResult>, ICallable, IPlatformOperatorRequest, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
