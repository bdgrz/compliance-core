using Cntryl.Portia;
using Badger.Features.NativeOperations.Models;
namespace Badger.Tests.Features.NativeOperations.Tests;

[Discriminator("test.native-http.child", 1)]
sealed record NativeHttpChildRequest(Uuid CommandId) : IRequest<UnitResult>, IIdentifiedRequest
{
    public Uuid RequestId => CommandId;
}
