using Cntryl.Portia;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Tenants.Contracts;
namespace Badger.Features.Tenants.Commands;

[Discriminator("bdgrz.tenant.offboard", 2)]
public sealed record OffboardTenant(Uuid CommandId, Uuid TenantId, string Reason, long ExpectedRevision)
    : IRequest<UnitResult>, ICallable, IPlatformOperatorRequest, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
