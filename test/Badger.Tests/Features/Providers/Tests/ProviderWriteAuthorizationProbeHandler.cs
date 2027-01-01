using Cntryl.Portia;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Commands;
namespace Badger.Tests.Features.Providers.Tests;

sealed class ProviderWriteAuthorizationProbeHandler : IRequestHandler<RecordProvider, OperationAcceptedResponse>
{
    public ValueTask<Result<OperationAcceptedResponse>> HandleAsync(IRequestContext<RecordProvider> context, CancellationToken ct) =>
        ValueTask.FromResult(Result<OperationAcceptedResponse>.Success(
            new OperationAcceptedResponse(context.RequestId, "/operations", DateTimeOffset.UnixEpoch)));
}
