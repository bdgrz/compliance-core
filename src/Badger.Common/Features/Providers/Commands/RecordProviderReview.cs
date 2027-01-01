using Cntryl.Portia;
using Badger.Features.Providers.Contracts;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Providers.Models;
namespace Badger.Features.Providers.Commands;

/// <summary>
///     Requests the acting member's personal due-diligence conclusion. <paramref name="ReviewId" /> is the logical
///     identity; admission freezes the review and answers 202, and the review process records it once the exact
///     report revision is held. HTTP-only: it is deliberately not an MCP tool, so a machine cannot sign a review.
/// </summary>
[Discriminator("bdgrz.provider.review.record", 1)]
public sealed record RecordProviderReview(Uuid ReviewId, Uuid TenantId, Uuid ProviderId, ProviderReviewContent Content)
    : IRequest<OperationAcceptedResponse>, IProviderManagementRequest, IClientManagementMutationRequest,
        IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => ReviewId;
}
