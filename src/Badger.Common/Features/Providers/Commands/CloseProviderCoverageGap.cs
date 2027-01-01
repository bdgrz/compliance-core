using Cntryl.Portia;
using Badger.Features.Providers.Contracts;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Providers.Models;
namespace Badger.Features.Providers.Commands;

/// <summary>
///     Closes an open provider gap once, against newer or different coverage evidence, at the expected revision of
///     the gap owner. <paramref name="CommandId" /> is the logical identity of the closure.
/// </summary>
[Discriminator("bdgrz.provider.coverage_gap.close", 1)]
public sealed record CloseProviderCoverageGap(Uuid CommandId, Uuid TenantId, Uuid ProviderId, Uuid GapId,
    long ExpectedRevision, ProviderCoverageGapClosureContent Content)
    : IRequest<ProviderCoverageGapRegistration>, IProviderManagementRequest, IClientManagementMutationRequest,
        IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
