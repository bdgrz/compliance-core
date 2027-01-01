using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.PolicyDistribution.Commands;

/// <summary>
///     Launches acknowledgement of the exact current approved policy version, freezing the
///     audience from the given roster snapshot. <paramref name="CampaignId" /> is the logical operation identity.
/// </summary>
[Discriminator("bdgrz.policy_campaign.launch", 2)]
public sealed record LaunchPolicyCampaign(Uuid CampaignId, Uuid TenantId, Uuid ProgramId, Uuid PolicyId,
    long PolicyVersion, Uuid RosterSnapshotId, DateOnly DueOn, string? Instructions = null)
    : IRequest<CampaignRegistration>, IProgramScopedRequest, IClientManagementMutationRequest,
        IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CampaignId;
}
