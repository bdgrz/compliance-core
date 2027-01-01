using Cntryl.Portia;
using Badger.Features.Tenants.Contracts;
namespace Badger.Features.Tenants.Commands;

[Discriminator("bdgrz.platform.operator.revoke", 1)]
public sealed record RevokePlatformOperator(Uuid UserId, string Reason, Uuid CommandId,
    ulong ExpectedRevision, Uuid AssignmentId) : IRequest, ICallable, IPlatformOperatorRequest, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
