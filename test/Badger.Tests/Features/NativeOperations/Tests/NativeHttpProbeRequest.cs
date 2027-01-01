using Cntryl.Portia;
using Badger.Features.NativeOperations.Models;
namespace Badger.Tests.Features.NativeOperations.Tests;

[Discriminator("test.native-http.probe", 1)]
sealed record NativeHttpProbeRequest(Uuid CommandId) : IRequest<UnitResult>, IIdentifiedRequest
{
    public Uuid RequestId => CommandId;
}
