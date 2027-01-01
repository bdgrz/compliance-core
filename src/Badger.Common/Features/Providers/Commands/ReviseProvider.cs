using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Providers.Contracts;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Models;
namespace Badger.Features.Providers.Commands;

/// <summary>
///     Appends authored provider facts at the expected revision. <paramref name="CommandId" /> is the logical identity
///     of the operation. The answer is the fixed 202 acknowledgment while the name claim and the record fact follow.
/// </summary>
[Discriminator("bdgrz.provider.revise", 1)]
public sealed record ReviseProvider(Uuid CommandId, Uuid TenantId, Uuid ProviderId, long ExpectedRevision,
    ProviderContent Content)
    : IRequest<OperationAcceptedResponse>, IProviderManagementRequest, IClientManagementMutationRequest, ICallable,
        IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
