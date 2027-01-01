using Cntryl.Portia;
using Badger.Features.Providers.Contracts;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Providers.Models;
namespace Badger.Features.Providers.Commands;

/// <summary>Records a provider coverage gap. <paramref name="GapId" /> is the logical identity of the creation.</summary>
[Discriminator("bdgrz.provider.coverage_gap.record", 1)]
public sealed record RecordProviderCoverageGap(Uuid GapId, Uuid TenantId, Uuid ProviderId,
    ProviderCoverageGapContent Content) : IRequest<ProviderCoverageGapRegistration>,
    IProviderManagementRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => GapId;
}
