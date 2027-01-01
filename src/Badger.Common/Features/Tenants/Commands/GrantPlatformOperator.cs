using Cntryl.Portia;
using Badger.Features.Tenants.Contracts;
namespace Badger.Features.Tenants.Commands;

[Discriminator("bdgrz.platform.operator.grant", 1)]
public sealed record GrantPlatformOperator(Uuid UserId, string Reason, Uuid CommandId,
    ulong ExpectedRevision) : IRequest, ICallable, IPlatformOperatorRequest, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
