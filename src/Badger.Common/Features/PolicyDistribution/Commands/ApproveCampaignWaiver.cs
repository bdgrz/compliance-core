using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.PolicyDistribution.Commands;

/// <summary>
///     The Compliance Lead's personal approval of a bounded exception of at most 12 months.
///     HTTP-only. An excepted person never counts as acknowledged. The campaign admits the complete result first
///     (<paramref name="ExpectedCampaignRevision" /> is the campaign's logical revision).
/// </summary>
[Discriminator("bdgrz.campaign.waiver.approve", 2)]
public sealed record ApproveCampaignWaiver(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid CampaignId,
    Uuid PersonId, string Reason, DateOnly ExpiresOn, long ExpectedCampaignRevision)
    : IRequest<OperationAcceptedResponse>, IProgramScopedRequest, IClientManagementMutationRequest,
        IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
