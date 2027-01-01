using Cntryl.Portia;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.PolicyDistribution.Queries;

/// <summary>Reads a campaign's aggregate result as of a date (default today).</summary>
[Discriminator("bdgrz.campaign.get", 1)]
public sealed record GetCampaign(Uuid TenantId, Uuid ProgramId, Uuid CampaignId,
    DateOnly? AsOf = null)
    : IReadOnlyRequest, IRequest<CampaignView>, IProgramReadRequest, ICallable;
